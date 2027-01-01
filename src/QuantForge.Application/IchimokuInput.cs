using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

/// <summary>Préparation et justificatifs identiques pour un rejeu isolé et une grille.</summary>
internal sealed record IchimokuInput(
    IEnumerable<IchimokuReplayMinute> Minutes,
    FuturesContractSegment[]? Segments,
    bool Exploratory,
    bool Diagnostic,
    bool Resolved,
    Func<IchimokuReplayReport, object> Report
) {
    public static IchimokuInput Prepare(ExperimentRequest request)
    {
        if (request.Mode.Name == "Replay")
        {
            var input = Load<IchimokuReplayMinute[]>(request["data"]);
            if (input.Any(minute => minute is null || minute.Bar is null))
                throw new InvalidDataException("Minute ou bougie Ichimoku absente.");
            return new(input, null, false, false, false, report => report);
        }
        if (request.Mode.Name == "Observed")
        {
            var source = EsMinuteCsv.Parse(File.ReadLines(request["data"]), TimeZoneInfo.Utc, timestampIsEnd: false);
            var observed = EsObservedCalendar.Prepare(source)
                .Select(item => new IchimokuReplayMinute(item.Bar, item.PriorSession,
                    item.LiquidationBarStartUtc, item.ScheduledBreak));
            return new(observed, null, true, false, false, report => report);
        }
        var sessions = Load<EsReplaySession[]>(request["sessions"]);
        var segments = Load<FuturesContractSegment[]>(request["rolls"]);
        _ = new FuturesRollSchedule(segments);
        var equalEvents = request.Mode.Name == "EqualEvents";
        var resolved = request.Mode.Name is "Resolved" or "EqualEvents";
        var diagnostic = request.Inputs.ContainsKey("statusManifest");
        var requireProvenance = request.Inputs.ContainsKey("normalizedDirectory");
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
                var matching = segments.Where(item => missing >= item.StartUtc && missing.AddMinutes(1) <= item.EndUtc).ToArray();
                if (matching.Length != 1 || !expected.TryAdd(missing, matching[0].ContractId))
                    throw new ArgumentException($"Échéance absente ou minute dupliquée : {missing:O}.");
            }
            var statusManifest = Load<EsStatusEvidenceManifest>(request["statusManifest"]);
            if (statusManifest.Segments is null) throw new ArgumentException("Segments de statut absents.");
            if (requireProvenance)
                provenance = EsOhlcvProvenance.ValidateAndRead(request["data"], request["normalizedDirectory"], request["rawDirectory"], sessions,
                    segments.Select(segment => new EsOhlcvContractSegment(segment.ContractId, segment.StartUtc, segment.EndUtc)).ToArray(), statusManifest);
            foreach (var session in sessions)
            {
                var activeRoll = segments.Where(item => item.StartUtc <= session.OpenUtc && session.CloseUtc <= item.EndUtc).ToArray();
                var activeStatus = statusManifest.Segments.Where(item => item is not null &&
                    item.StartUtc <= session.OpenUtc && session.CloseUtc <= item.EndUtc).ToArray();
                if (activeRoll.Length != 1 || activeStatus.Length != 1 || activeRoll[0].ContractId != activeStatus[0].ContractId)
                    throw new InvalidDataException($"Échéance et statut incompatibles pour la séance {session.OpenUtc:O}.");
            }
            if (resolved) resolvedEvidence = equalEvents
                ? EsResolvedInterruptionEvidence.InspectEqualEventVariant(sessions, request["statusDirectory"], statusManifest)
                : EsResolvedInterruptionEvidence.Inspect(sessions, request["statusDirectory"], statusManifest);
            else
            {
                var interruptions = EsUnscheduledInterruptionGuard.Inspect(sessions, request["statusDirectory"], statusManifest);
                if (interruptions.Count > 0)
                {
                    var first = interruptions.OrderBy(item => item.ReceivedUtc, StringComparer.Ordinal).First();
                    throw new InvalidDataException($"Interruption ou statut non négociable : contrat {first.ContractId}, événement {first.EventUtc}, réception {first.ReceivedUtc}, action {first.Action}, raison {first.Reason}.");
                }
            }
            evidence = EsMissingBarEvidence.Validate(expected, request["statusDirectory"], request["coverageAssumption"], statusManifest);
            // Vérifier une fois toutes les minutes déclarées, même sans conserver la trace.
            // Chaque séance est déjà rattachée à une échéance unique et un segment de statut.
            foreach (var (instant, contract) in expected)
                if (!evidence.TryGetValue(instant, out var proof) || proof.ContractId != contract)
                    throw new InvalidDataException($"Échéance de statut incohérente à {instant:O}.");
        }
        var bars = provenance?.Candles ?? (request.Mode.Name == "CalendarV1" || diagnostic
            ? BacktestCandleCsv.Parse(File.ReadLines(request["data"]), new Instrument("ES", "CME", "USD", 0.25m))
            : EsMinuteCsv.Parse(File.ReadLines(request["data"]), TimeZoneInfo.Utc, timestampIsEnd: false));
        var resolvedMinutes = new HashSet<DateTimeOffset>();
        if (resolved)
        {
            var candleTimes = provenance!.Candles.Select(candle => candle.OpenTimeUtc).ToHashSet();
            foreach (var proof in resolvedEvidence!)
            {
                var minute = proof.Interruption.MinuteStartUtc;
                var matching = segments.Where(segment => segment.StartUtc <= minute && minute.AddMinutes(1) <= segment.EndUtc).ToArray();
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
        return new(minutes, segments, false, diagnostic, resolved, ReportWithEvidence);

        object ReportWithEvidence(IchimokuReplayReport report)
        {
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
                return new { provenance!.ReplaySha256, provenance.Partitions, ResolvedEvidence = resolvedEvidence, Replay = report };
            if (provenance is not null)
                return new { provenance.ReplaySha256, provenance.Partitions, Replay = report };
            return report;
        }
    }
}
