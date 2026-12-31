using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text;
using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

string? manifestPath = null;
string? protocolPath = null;
if (args.Length >= 4 && args[^4] == "--manifest" && args[^2] == "--protocol")
{
    manifestPath = args[^3];
    protocolPath = args[^1];
    args = args[..^4];
}
else if (args.Length >= 2 && args[^2] == "--manifest")
{
    manifestPath = args[^1];
    args = args[..^2];
}
if (manifestPath is not null)
{
    var ichimoku = args.Length > 0 && args[0] is "ichimoku-csv-observed" or "ichimoku-replay" or "ichimoku-csv-unknown" or "ichimoku-csv" or "ichimoku-csv-v1" or "ichimoku-csv-v1-diagnostic" or "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
    var ict = args.Length > 0 && args[0] == "ict-replay";
    if (args.Length == 0 || (!ichimoku && !(protocolPath is not null && (OrbExperimentCliManifest.Supports(args[0]) || ict))))
    {
        Console.Error.WriteLine("L'option --manifest exige une expérience prise en charge ; les expériences ORB et ICT exigent aussi --protocol.");
        return 2;
    }
}
if (args is not (["compare-es-data", _, _, _, _, _]
            or ["ichimoku-csv-observed", _, _]
            or ["ichimoku-csv-unknown", _, _, _]
            or ["ichimoku-csv", _, _, _, _]
            or ["ichimoku-csv-v1", _, _, _, _]
            or ["ichimoku-csv-v1-diagnostic", _, _, _, _, _, _, "AssumedCompleteSourceNoTrades"]
            or ["ichimoku-csv-v1-provenance", _, _, _, _, _, _, "AssumedCompleteSourceNoTrades", _, _]
            or ["ichimoku-csv-v1-resolved", _, _, _, _, _, _, "AssumedCompleteSourceNoTrades", _, _]
            or ["ichimoku-csv-v1-equal-events", _, _, _, _, _, _, "AssumedCompleteSourceNoTrades", _, _]
            or ["verify-es-provenance", _, _, _, _, _, _]
            or ["ichimoku-replay", _, _]
            or ["ict-replay", _, _, _, _, _, _]
            or ["ict-replay", _, _, _, _, _, _, _]
            or ["validate", _]
            or ["size", _, _]
            or ["simulate", _, _]
            or ["backtest", _, _, _]
            or ["compare-2023", _, _, _, _, _]
            or ["study-2023", _, _, _, _]
            or ["replay-2023", _, _, _, _]
            or ["replay-march-2023", _, _, _, _]
            or ["fetch-bars", _, _, _])
) {
    Console.Error.WriteLine(
        "Usage : compare-es-data <local.csv> <databento.csv> <symbole> <début UTC> <fin UTC exclusive> | ichimoku-csv-observed <options.json> <fichier.csv> | ichimoku-csv-unknown <options.json> <fichier.csv> <séances.json> | ichimoku-csv ou ichimoku-csv-v1 <options.json> <fichier.csv> <séances.json> <échéances.json> | ichimoku-csv-v1-diagnostic <options.json> <fichier.csv> <séances.json> <échéances.json> <répertoire-status> <manifeste-status.json> AssumedCompleteSourceNoTrades | ichimoku-replay <options.json> <minutes.json> | compare-2023 <orb.json> <options.json> <universe.json> <directory> <strategies.json> | study-2023 ou replay-2023 <orb.json> <options.json> <universe.json> <directory> | replay-march-2023 <orb.json> <options.json> <symbol> <bars.json> | fetch-bars <symbol> <start-utc> <end-exclusive-utc> | backtest <orb.json> <options.json> <history.csv> | validate <orb.json> | simulate <orb.json> <day.json> | size <orb.json> <scenario.json>");
    Console.Error.WriteLine("Provenance ES : verify-es-provenance <bougies.csv> <séances.json> <échéances.json> <manifeste-status.json> <répertoire-normalisé> <répertoire-brut> | ichimoku-csv-v1-provenance <options.json> <bougies.csv> <séances.json> <échéances.json> <répertoire-status> <manifeste-status.json> AssumedCompleteSourceNoTrades <répertoire-normalisé> <répertoire-brut>");
    Console.Error.WriteLine("Interruptions résolues : ichimoku-csv-v1-resolved <options.json> <bougies.csv> <séances.json> <échéances.json> <répertoire-status> <manifeste-status.json> AssumedCompleteSourceNoTrades <répertoire-normalisé> <répertoire-brut>");
    Console.Error.WriteLine("Variante horloges égales : ichimoku-csv-v1-equal-events <options.json> <bougies.csv> <séances.json> <échéances.json> <répertoire-status> <manifeste-status.json> AssumedCompleteSourceNoTrades <répertoire-normalisé> <répertoire-brut>");
    Console.Error.WriteLine("ICT : ict-replay <options.json> <bougies.csv> <séances.json> <manifeste-partition.json> <manifeste-status.json> <répertoire-status> [ESH3|ESM3] [--manifest <nouveau.json> --protocol <protocole.md>]");
    return 2;
}

try
{
    var options = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    var sourceIdentity = protocolPath is null ? null : ExperimentSourceIdentity.Capture(Directory.GetCurrentDirectory(), protocolPath);
    var orbManifest = manifestPath is not null && OrbExperimentCliManifest.Supports(args[0]);
    var ictManifest = manifestPath is not null && args[0] == "ict-replay";
    var experimentManifest = manifestPath is null ? null : ictManifest
        ? IctReplayCli.StartManifest(args, protocolPath!, sourceIdentity)
        : orbManifest
        ? OrbExperimentCliManifest.Start(args, options, protocolPath!, sourceIdentity)
        : ExperimentCliManifest.Start(args, options, protocolPath, sourceIdentity);
    void EmitExperiment(object value)
    {
        var output = JsonSerializer.Serialize(value, options);
        if (experimentManifest is not null)
        {
            var bytes = Encoding.UTF8.GetBytes(output + Console.Out.NewLine);
            experimentManifest.WriteNew(manifestPath!, args[0], bytes, orbManifest ? OrbExperimentCliManifest.GetParameters(args) : null);
            using var stream = Console.OpenStandardOutput();
            stream.Write(bytes);
        }
        else Console.WriteLine(output);
    }

    if (args[0] == "ict-replay")
    {
        var result = IctReplayCli.Run(args, options);
        EmitExperiment(result);
        return result.Complete ? 0 : 1;
    }

    if (args[0] == "fetch-bars")
    {
        var key = Environment.GetEnvironmentVariable("ALPACA_API_KEY");
        var secret = Environment.GetEnvironmentVariable("ALPACA_API_SECRET");
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Définir ALPACA_API_KEY et ALPACA_API_SECRET dans l’environnement.");
        string[] formats = ["O", "yyyy-MM-ddTHH:mm:ssK"];
        if (!System.Text.RegularExpressions.Regex.IsMatch(args[2], @"(Z|[+-]\d{2}:\d{2})$") ||
            !System.Text.RegularExpressions.Regex.IsMatch(args[3], @"(Z|[+-]\d{2}:\d{2})$") ||
            !DateTimeOffset.TryParseExact(args[2], formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var start) ||
            !DateTimeOffset.TryParseExact(args[3], formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var end))
            throw new ArgumentException("Horodatages ISO attendus avec décalage explicite.");
        using var http = new HttpClient { BaseAddress = new Uri("https://data.alpaca.markets/") };
        http.DefaultRequestHeaders.Add("APCA-API-KEY-ID", key);
        http.DefaultRequestHeaders.Add("APCA-API-SECRET-KEY", secret);
        var bars = await new AlpacaHistoricalBarsClient(http).GetMinuteBarsAsync(args[1], start, end);
        Console.WriteLine(AlpacaBarJson.Format(bars));
        return 0;
    }

    if (args[0] == "compare-es-data")
    {
        static DateTimeOffset ParseUtc(string value)
        {
            if (!value.EndsWith("Z", StringComparison.Ordinal) ||
                !DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var time) || time.Offset != TimeSpan.Zero)
                throw new ArgumentException("Horodatage UTC avec Z attendu.");
            return time;
        }

        var local = EsMinuteCsv.Parse(File.ReadLines(args[1]), TimeZoneInfo.Utc, timestampIsEnd: false);
        var vendor = EsVendorComparison.ParseDatabento(File.ReadLines(args[2]), args[3], pricesInPoints: true);
        var comparison = EsVendorComparison.Compare(local, vendor, ParseUtc(args[4]), ParseUtc(args[5]));
        Console.WriteLine(JsonSerializer.Serialize(comparison, options));
        return 0;
    }
    if (args[0] == "ichimoku-csv-observed")
    {
        var config = Load<IchimokuReplayConfig>(args[1]);
        var bars = EsMinuteCsv.Parse(File.ReadLines(args[2]), TimeZoneInfo.Utc, timestampIsEnd: false);
        var minutes = EsObservedCalendar.Prepare(bars)
            .Select(item => new IchimokuReplayMinute(item.Bar, item.PriorSession,
                item.LiquidationBarStartUtc, item.ScheduledBreak));
        EmitExperiment(IchimokuReplay.Run(minutes, config.ToOptions(), exploratory: true));
        return 0;
    }
    if (args[0] == "verify-es-provenance")
    {
        var sessions = Load<EsReplaySession[]>(args[2]);
        var segments = Load<FuturesContractSegment[]>(args[3]);
        _ = new FuturesRollSchedule(segments);
        var status = Load<EsStatusEvidenceManifest>(args[4]);
        var provenance = EsOhlcvProvenance.ValidateAndRead(args[1], args[5], args[6], sessions,
            segments.Select(segment => new EsOhlcvContractSegment(segment.ContractId, segment.StartUtc, segment.EndUtc)).ToArray(), status);
        Console.WriteLine(JsonSerializer.Serialize(new { provenance.ReplaySha256, provenance.Partitions, CandleCount = provenance.Candles.Count }, options));
        return 0;
    }
    if (args[0] is "ichimoku-csv" or "ichimoku-csv-unknown" or "ichimoku-csv-v1" or "ichimoku-csv-v1-diagnostic" or "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events")
    {
        var config = Load<IchimokuReplayConfig>(args[1]);
        var sessions = Load<EsReplaySession[]>(args[3]);
        var segments = args[0] != "ichimoku-csv-unknown" ? Load<FuturesContractSegment[]>(args[4]) : null;
        var rolls = segments is null ? null : new FuturesRollSchedule(segments);
        var equalEvents = args[0] == "ichimoku-csv-v1-equal-events";
        var resolved = args[0] is "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
        var diagnostic = args[0] is "ichimoku-csv-v1-diagnostic" or "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
        var requireProvenance = args[0] is "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
        EsOhlcvProvenanceResult? provenance = null;
        IReadOnlyList<EsResolvedInterruptionEvidenceRecord>? resolvedEvidence = null;
        if (diagnostic) sessions = sessions.Select(EsEarlyCloseLiquidation.Apply).ToArray();
        IReadOnlyDictionary<DateTimeOffset, EsMissingBarEvidenceRecord>? evidence = null;
        if (diagnostic)
        {
            var expected = new Dictionary<DateTimeOffset, string>();
            foreach (var session in sessions)
            foreach (var missing in session.MissingBarMinutes ?? [])
            {
                var matching = segments!.Where(item => missing >= item.StartUtc && missing.AddMinutes(1) <= item.EndUtc).ToArray();
                if (matching.Length != 1 || !expected.TryAdd(missing, matching[0].ContractId))
                    throw new ArgumentException($"Échéance absente ou minute dupliquée : {missing:O}.");
            }
            var statusManifest = Load<EsStatusEvidenceManifest>(args[6]);
            if (statusManifest.Segments is null) throw new ArgumentException("Segments de statut absents.");
            if (requireProvenance)
                provenance = EsOhlcvProvenance.ValidateAndRead(args[2], args[8], args[9], sessions,
                    segments!.Select(segment => new EsOhlcvContractSegment(segment.ContractId, segment.StartUtc, segment.EndUtc)).ToArray(), statusManifest);
            foreach (var session in sessions)
            {
                var activeRoll = segments!.Where(item => item.StartUtc <= session.OpenUtc && session.CloseUtc <= item.EndUtc).ToArray();
                var activeStatus = statusManifest.Segments.Where(item => item is not null &&
                    item.StartUtc <= session.OpenUtc && session.CloseUtc <= item.EndUtc).ToArray();
                if (activeRoll.Length != 1 || activeStatus.Length != 1 || activeRoll[0].ContractId != activeStatus[0].ContractId)
                    throw new InvalidDataException($"Échéance et statut incompatibles pour la séance {session.OpenUtc:O}.");
            }
            if (resolved) resolvedEvidence = equalEvents
                ? EsResolvedInterruptionEvidence.InspectEqualEventVariant(sessions, args[5], statusManifest)
                : EsResolvedInterruptionEvidence.Inspect(sessions, args[5], statusManifest);
            else
            {
                var interruptions = EsUnscheduledInterruptionGuard.Inspect(sessions, args[5], statusManifest);
                if (interruptions.Count > 0)
                {
                    var first = interruptions.OrderBy(item => item.ReceivedUtc, StringComparer.Ordinal).First();
                    throw new InvalidDataException($"Interruption ou statut non négociable : contrat {first.ContractId}, événement {first.EventUtc}, réception {first.ReceivedUtc}, action {first.Action}, raison {first.Reason}.");
                }
            }
            evidence = EsMissingBarEvidence.Validate(expected, args[5], args[7], statusManifest);
        }
        var bars = provenance?.Candles ?? (args[0] is "ichimoku-csv-v1" or "ichimoku-csv-v1-diagnostic" or "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events"
            ? BacktestCandleCsv.Parse(File.ReadLines(args[2]), new Instrument("ES", "CME", "USD", 0.25m))
            : EsMinuteCsv.Parse(File.ReadLines(args[2]), TimeZoneInfo.Utc, timestampIsEnd: false));
        var resolvedMinutes = new HashSet<DateTimeOffset>();
        if (resolved)
        {
            var candleTimes = provenance!.Candles.Select(candle => candle.OpenTimeUtc).ToHashSet();
            foreach (var proof in resolvedEvidence!)
            {
                var minute = proof.Interruption.MinuteStartUtc;
                var matching = segments!.Where(segment => segment.StartUtc <= minute && minute.AddMinutes(1) <= segment.EndUtc).ToArray();
                if (matching.Length != 1 || matching[0].ContractId != proof.ContractId ||
                    !candleTimes.Contains(minute) || !resolvedMinutes.Add(minute))
                    throw new InvalidDataException($"Preuve d'interruption sans bougie ou échéance unique : {minute:O}.");
            }
        }
        var minutes = EsReplayCalendar.Prepare(bars, sessions, allowMissingBarMinutes: diagnostic)
            .Select(item => new IchimokuReplayMinute(item.Bar, item.PriorSession,
                item.LiquidationBarStartUtc, item.ScheduledBreak,
                MissingBarBefore: item.MissingBarBefore, MissingBarMinutesBefore: item.MissingBarMinutesBefore,
                ResolvedInterruption: resolvedMinutes.Contains(item.Bar.OpenTimeUtc)));
        var report = IchimokuReplay.Run(minutes, config.ToOptions(), rolls,
            exploratory: rolls is null, allowMissingBarMinutes: diagnostic, requireFlatAtBreak: diagnostic,
            allowResolvedInterruptions: resolved);
        if (diagnostic)
        {
            var audited = report.MissingBars!.Select(item =>
            {
                var proof = evidence![item.StartUtc];
                if (proof.ContractId != item.ContractId) throw new InvalidDataException("Échéance de statut incohérente.");
                return item with { StatusSource = proof.Source, StatusSha256 = proof.StatusSha256,
                    LastStatusReceivedUtc = proof.LastStatusReceivedUtc, StatusInstrumentId = proof.InstrumentId,
                    LastStatusEventUtc = proof.LastStatusEventUtc, LastStatusAction = proof.LastStatusAction,
                    LastStatusTrading = proof.LastStatusTrading, StatusCoverageAssumption = proof.StatusCoverageAssumption };
            }).ToArray();
            report = report with { MissingBars = audited, IntraminuteStatusPolicy = equalEvents ? "EqualEventFlatOnly" : resolved ? "ResolvedFlatOnly" : "RejectUnscheduledAndUnknown" };
        }
        if (resolved)
            EmitExperiment(new { provenance!.ReplaySha256, provenance.Partitions, ResolvedEvidence = resolvedEvidence, Replay = report });
        else if (provenance is not null)
            EmitExperiment(new { provenance.ReplaySha256, provenance.Partitions, Replay = report });
        else EmitExperiment(report);
        return 0;
    }
    if (args[0] == "ichimoku-replay")
    {
        var config = Load<IchimokuReplayConfig>(args[1]);
        var replay = IchimokuReplay.Run(Load<IchimokuReplayMinute[]>(args[2]), config.ToOptions());
        EmitExperiment(replay);
        return 0;
    }

    var settings = Load<OpeningRangeBreakoutSettings>(args[1]);
    switch (args[0])
    {
        case "compare-2023":
            var comparison = HistoricalReplay.Compare2023(
                settings,
                Load<BacktestOptions>(args[2]),
                Load<HistoricalUniverse>(args[3]),
                Load<IntradayPlan[]>(args[5]),
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            EmitExperiment(comparison);
            return 0;

        case "study-2023":
            var study = AnnualStudy.Run(
                settings,
                Load<BacktestOptions>(args[2]),
                Load<HistoricalUniverse>(args[3]),
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            EmitExperiment(study);
            return 0;

        case "replay-2023":
            var universe = Load<HistoricalUniverse>(args[3]);
            var annual = HistoricalReplay.Run2023(
                settings,
                Load<BacktestOptions>(args[2]),
                universe,
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            EmitExperiment(new { universe, annual.Strategy, annual.Options,
                annual.WarmupDays, annual.FinalUsd, annual.Metrics, annual.Sessions });
            return 0;

        case "replay-march-2023":
            var symbol = args[3].ToUpperInvariant();
            if (symbol.Length == 0 || !symbol.All(char.IsAsciiLetter))
                throw new ArgumentException("Symbole invalide.");
            var minutes = Load<AlpacaBar[]>(args[4]).Select(bar =>
            {
                if (bar is null) throw new InvalidDataException("Bougie absente.");
                var end = bar.StartUtc.AddMinutes(1);
                return new HistoricalMinuteBar(symbol, bar.StartUtc, end, end,
                    bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
            });
            var replay = HistoricalReplay.Run(settings, Load<BacktestOptions>(args[2]), symbol, minutes);
            EmitExperiment(replay);
            return 0;

        case "backtest":
            var run = BacktestEngine.Run(
                settings,
                Load<BacktestOptions>(args[2]),
                DemoCsv.Parse(File.ReadLines(args[3])),
                DemoCsv.Schedule
            );
            EmitExperiment(run);
            return 0;

        case "simulate":
            var report = SyntheticSession.Run(settings, Load<SyntheticDay>(args[2]));
            EmitExperiment(report);
            return 0;

        case "size":
            var result = PositionSizer.Calculate(settings, Load<SizingInput>(args[2]));
            Console.WriteLine(JsonSerializer.Serialize(result, options));
            return 0;
    }

    settings.Validate();
    Console.WriteLine(
        $"Configuration ORB valide ({settings.OpeningMinutes} min, {settings.MaxCandidates} candidats maximum).");
    return 0;

    T Load<T>(string path) where T : class
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
               ?? throw new JsonException("Configuration vide.");
    }
}
catch (Exception error) when (error is InvalidOperationException or TimeZoneNotFoundException or JsonException or IOException or UnauthorizedAccessException or ArgumentException
                                  or FormatException or OverflowException or HttpRequestException or InvalidDataException or TaskCanceledException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
