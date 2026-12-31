using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

internal sealed record IctReplayCliStop(
    DateTimeOffset? AtUtc,
    bool AtUtcIsEstimated,
    DateTimeOffset? LastProcessedEndUtc,
    string Stage,
    string Reason);

internal sealed record IctReplayCliReport(
    bool Complete,
    string CalendarBasis,
    string CalendarPath,
    string ExpiryId,
    string StatusEvidence,
    string StatusCoverageAssumption,
    string AvailabilityAssumption,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    IctReplayResult Result,
    IctReplayCliStop? Stop);

/// <summary>Commande exploratoire ES : les empreintes attestent uniquement la cohérence locale.</summary>
internal static class IctReplayCli
{
    private static readonly Instrument _instrument = new("ES", "CME", "USD", 0.25m);

    private static (string Contract, string InstrumentId) SelectContract(string[] args) =>
        (args.Length == 7 ? "ESH3" : args[7]) switch
        {
            "ESH3" => ("ESH3", "206299"),
            "ESM3" => ("ESM3", "95414"),
            _ => throw new ArgumentException("Échéance ICT non prise en charge : ESH3 ou ESM3 requis.")
        };

    public static ExperimentManifestSession StartManifest(
        string[] args,
        string protocolPath,
        ExperimentSourceSnapshot? sourceIdentity
    ) {
        var (contract, _) = SelectContract(args);
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = args[1],
            ["data"] = args[2],
            ["sessions"] = args[3],
            ["partitionManifest"] = args[4],
            ["statusManifest"] = args[5],
            ["statusData"] = Path.Combine(args[6], contract + ".csv"),
            ["protocol"] = protocolPath,
            ["consoleAssembly"] = typeof(IctReplayCli).Assembly.Location,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(IctReplayEngine).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        return ExperimentManifestSession.Start(files, sourceIdentity);
    }

    public static IctReplayCliReport Run(string[] args, JsonSerializerOptions options)
    {
        var (contract, instrumentId) = SelectContract(args);
        var settings = JsonSerializer.Deserialize<IctReplaySettings>(File.ReadAllText(args[1]), options)
            ?? throw new JsonException("Configuration ICT absente.");
        var sessions = JsonSerializer.Deserialize<IctContextSession[]>(File.ReadAllText(args[3]), options)
            ?? throw new JsonException("Séances ICT absentes.");
        if (sessions.Length == 0 || sessions.Any(s => s is null || s.Breaks is null || s.Breaks.Any(p => p is null)))
            throw new InvalidDataException("Séances ICT absentes ou incomplètes.");
        ValidatePartition(args[2], args[4], sessions, contract, instrumentId);
        ValidateStatuses(args[5], args[6], sessions, options, contract, instrumentId);

        var first = sessions[0].OpenUtc;
        var end = sessions[^1].CloseUtc;
        var engine = new IctReplayEngine(_instrument, settings);
        var bars = BacktestCandleCsv.Parse(File.ReadLines(args[2]), _instrument)
            .SkipWhile(bar => bar.OpenTimeUtc < first)
            .TakeWhile(bar => bar.OpenTimeUtc < end);
        DateTimeOffset? lastEnd = null;
        DateTimeOffset? attemptedOpen = null;
        var stage = "Frames";
        try
        {
            foreach (var frame in IctSessionFrames.Prepare(bars, sessions, IctCalendarBasis.Hypothetical, contract))
            {
                attemptedOpen = frame.Bar.OpenTimeUtc;
                stage = "Replay";
                engine.Observe(frame);
                lastEnd = frame.Bar.CloseTimeUtc;
                attemptedOpen = null;
                stage = "Frames";
            }
            stage = "Finish";
            var finished = engine.Finish(end);
            return new(true, "Hypothetical", Path.GetFullPath(args[3]), contract, "RetrospectivePreflight",
                EsMissingBarEvidence.RequiredCoverageAssumption, "BarCloseAssumed", first, end, finished, null);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or InvalidDataException or IOException or
                                      FormatException or OverflowException or JsonException or UnauthorizedAccessException)
        {
            var at = attemptedOpen ?? NextExpected(sessions, lastEnd);
            return new(false, "Hypothetical", Path.GetFullPath(args[3]), contract, "RetrospectivePreflight",
                EsMissingBarEvidence.RequiredCoverageAssumption, "BarCloseAssumed", first, end, engine.Snapshot(),
                new IctReplayCliStop(at, true, lastEnd, stage, error.Message));
        }
    }

    private static void ValidateStatuses(
        string manifestPath,
        string statusDirectory,
        IctContextSession[] sessions,
        JsonSerializerOptions options,
        string contract,
        string instrumentId
    ) {
        var manifest = JsonSerializer.Deserialize<EsStatusEvidenceManifest>(File.ReadAllText(manifestPath), options)
            ?? throw new JsonException("Manifeste de statut ICT absent.");
        if (manifest.Segments is null || sessions.Any(session =>
            manifest.Segments.Count(segment => segment is not null && segment.StartUtc <= session.OpenUtc &&
                session.CloseUtc <= segment.EndUtc && segment.ContractId == contract && segment.InstrumentId == instrumentId) != 1))
            throw new InvalidDataException($"Statuts ICT absents ou identité {contract} incompatible.");
        var replaySessions = sessions.Select(session => new EsReplaySession(session.OpenUtc, session.CloseUtc,
            session.OpenUtc.AddMinutes(1))
        {
            Breaks = session.Breaks.Select(pause => new EsReplayBreak(pause.StartUtc, pause.EndUtc)).ToArray()
        }).ToArray();
        var incidents = EsUnscheduledInterruptionGuard.Inspect(replaySessions, statusDirectory, manifest);
        if (incidents.Count > 0)
            throw new InvalidDataException($"Interruption ou statut ICT non géré : {incidents[0].EventUtc}.");
    }

    private static DateTimeOffset NextExpected(IctContextSession[] sessions, DateTimeOffset? lastEnd)
    {
        if (lastEnd is null) return sessions[0].OpenUtc;
        for (var i = 0; i < sessions.Length; i++)
        {
            if (lastEnd < sessions[i].CloseUtc && lastEnd >= sessions[i].OpenUtc) return lastEnd.Value;
            if (lastEnd == sessions[i].CloseUtc)
                return i + 1 < sessions.Length ? sessions[i + 1].OpenUtc : lastEnd.Value;
        }
        return lastEnd.Value;
    }

    private static void ValidatePartition(
        string dataPath,
        string manifestPath,
        IctContextSession[] sessions,
        string contract,
        string instrumentId
    ) {
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var manifest = document.RootElement;
        if (manifest.ValueKind != JsonValueKind.Object ||
            manifest.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() !=
            manifest.EnumerateObject().Count())
            throw new InvalidDataException("Manifeste de partition ICT invalide ou dupliqué.");
        string Field(string name) => manifest.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.String
            ? item.GetString()! : throw new InvalidDataException($"Champ de partition absent : {name}.");
        if (Field("format") != "qf.ohlcv-csv.v1" || Field("instrument") != $"CME:{contract}" ||
            Field("rootSymbol") != "ES" || Field("rawSymbol") != contract || Field("assetClass") != "future" ||
            Field("exchange") != "CME" || Field("currency") != "USD" || Field("priceUnit") != "index_point" ||
            Field("tickSize") != "0.25" || Field("volumeUnit") != "contracts" || Field("interval") != "PT1M" || Field("source") != "Databento" ||
            Field("dataset") != "GLBX.MDP3" || Field("instrumentId") != instrumentId || Field("adjustment") != "none" ||
            Field("sourceTimestamp") != "minute_start_utc" ||
            Field("availabilityAssumption") != "bar_close_assumed_not_vendor_verified")
            throw new InvalidDataException($"Identité, unité ou hypothèse de partition {contract} incompatible.");
        if (!manifest.TryGetProperty("publisherId", out var publisher) || !publisher.TryGetInt32(out var publisherId) || publisherId != 1 ||
            !manifest.TryGetProperty("rowCount", out var rows) || !rows.TryGetInt64(out var rowCount) || rowCount <= 0)
            throw new InvalidDataException("Éditeur ou nombre de lignes de partition ICT incompatible.");
        if (!DateTimeOffset.TryParse(Field("startUtc"), out var start) || start.Offset != TimeSpan.Zero ||
            !DateTimeOffset.TryParse(Field("endUtc"), out var end) || end.Offset != TimeSpan.Zero || start >= end ||
            sessions.Any(s => s.OpenUtc < start || s.CloseUtc > end))
            throw new InvalidDataException("Bornes de partition incompatibles avec les séances.");
        using var stream = File.OpenRead(dataPath);
        var sha = Convert.ToHexString(SHA256.HashData(stream));
        if (!string.Equals(sha, Field("normalizedSha256"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Empreinte de partition ICT incorrecte.");
        if (File.ReadLines(dataPath).Skip(1).LongCount() != rowCount)
            throw new InvalidDataException("Nombre de lignes de partition ICT incompatible.");
    }
}
