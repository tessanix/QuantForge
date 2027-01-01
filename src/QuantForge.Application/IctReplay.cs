using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

namespace QuantForge.Application;

public sealed record IctReplayStop(
    DateTimeOffset? AtUtc,
    bool AtUtcIsEstimated,
    DateTimeOffset? LastProcessedEndUtc,
    string Stage,
    string Reason);

public sealed record IctReplayReport(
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
    IctReplayStop? Stop);

/// <summary>Chemins locaux vérifiés par la même procédure pour un rejeu ou un bloc de campagne.</summary>
public sealed record IctBlock(
    string Id,
    string Contract,
    string Data,
    string Sessions,
    string PartitionManifest,
    string StatusManifest,
    string StatusDirectory
) {
    public string StatusData => Path.Combine(StatusDirectory, Contract + ".csv");
}

internal sealed record IctValidatedInput(
    IctBlock Block,
    IctContextSession[] Sessions,
    IEnumerable<Candle> Bars)
{
    public IctReplayReport Report(IctReplayResult result, TrialStop? stop) =>
        new(result.Complete, "Hypothetical", Path.GetFullPath(Block.Sessions), Block.Contract,
            "RetrospectivePreflight", EsMissingBarEvidence.RequiredCoverageAssumption, "BarCloseAssumed",
            Sessions[0].OpenUtc, Sessions[^1].CloseUtc, result, stop is null ? null :
                new IctReplayStop(stop.AttemptedAtUtc, stop.AttemptedAtIsEstimated, stop.LastProcessedUtc, stop.Stage, stop.Reason));
}

/// <summary>Commande exploratoire ES : les empreintes attestent uniquement la cohérence locale.</summary>
public static class IctReplay
{
    internal static Instrument Instrument { get; } = new("ES", "CME", "USD", 0.25m);

    internal static (string Contract, string InstrumentId) SelectContract(string contract) =>
        contract switch
        {
            "ESH1" => ("ESH1", "5482"),
            "ESM1" => ("ESM1", "3853"),
            "ESU1" => ("ESU1", "1030"),
            "ESZ1" => ("ESZ1", "8858"),
            "ESH2" => ("ESH2", "5782"),
            "ESM2" => ("ESM2", "3403"),
            "ESU2" => ("ESU2", "97042"),
            "ESZ2" => ("ESZ2", "206323"),
            "ESH3" => ("ESH3", "206299"),
            "ESM3" => ("ESM3", "95414"),
            "ESU3" => ("ESU3", "3445"),
            "ESZ3" => ("ESZ3", "314863"),
            "ESH4" => ("ESH4", "17077"),
            _ => throw new ArgumentException("Échéance ICT non prise en charge : ESH1, ESM1, ESU1, ESZ1, ESH2, ESM2, ESU2, ESZ2, ESH3, ESM3, ESU3, ESZ3 ou ESH4 requis.")
        };

    internal static ExperimentManifestSession StartManifest(
        ExperimentRequest request,
        string protocolPath,
        ExperimentSourceSnapshot sourceIdentity
    ) {
        var (contract, _) = SelectContract(request["contract"]);
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = request.Config,
            ["data"] = request["data"],
            ["sessions"] = request["sessions"],
            ["partitionManifest"] = request["partitionManifest"],
            ["statusManifest"] = request["statusManifest"],
            ["statusData"] = Path.Combine(request["statusDirectory"], contract + ".csv"),
            ["protocol"] = protocolPath,
            ["applicationAssembly"] = typeof(ExperimentRunner).Assembly.Location,
            [HostAssembly.Role] = HostAssembly.Path,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(IctReplayEngine).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        return ExperimentManifestSession.Start(files, sourceIdentity);
    }

    internal static IctValidatedInput ValidateBlock(IctBlock block, JsonSerializerOptions options)
    {
        var (contract, instrumentId) = SelectContract(block.Contract);
        var sessions = JsonSerializer.Deserialize<IctContextSession[]>(File.ReadAllText(block.Sessions), options)
            ?? throw new JsonException("Séances ICT absentes.");
        if (sessions.Length == 0 || sessions.Any(s => s is null || s.Breaks is null || s.Breaks.Any(p => p is null)))
            throw new InvalidDataException("Séances ICT absentes ou incomplètes.");
        ValidatePartition(block.Data, block.PartitionManifest, sessions, contract, instrumentId);
        ValidateStatuses(block.StatusManifest, block.StatusDirectory, sessions, options, contract, instrumentId);

        var first = sessions[0].OpenUtc;
        var end = sessions[^1].CloseUtc;
        var bars = BacktestCandleCsv.Parse(File.ReadLines(block.Data), Instrument)
            .SkipWhile(bar => bar.OpenTimeUtc < first)
            .TakeWhile(bar => bar.OpenTimeUtc < end);
        return new(block, sessions, bars);
    }

    public static IctReplayReport Run(IctBlock block, IctReplaySettings settings)
    {
        var input = ValidateBlock(block, ExplorationSupport.Json);
        var (result, stop) = IctReplayEngine.RunSessions(Instrument, settings, input.Bars, input.Sessions, block.Contract);
        return input.Report(result, stop);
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
