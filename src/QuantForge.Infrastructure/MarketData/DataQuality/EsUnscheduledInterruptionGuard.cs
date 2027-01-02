using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Statut défavorable reçu ou survenu pendant une séance, sans perte de précision temporelle.</summary>
public sealed record EsUnscheduledInterruption(
    string ContractId,
    string InstrumentId,
    DateTimeOffset SessionOpenUtc,
    DateTimeOffset SessionCloseUtc,
    string EventUtc,
    string ReceivedUtc,
    string Action,
    string Reason,
    string IsTrading,
    string StatusSha256
);

/// <summary>
/// Contrôle conservateur des interruptions : les bornes et la complétude déclarées ne prouvent ni origine ni exhaustivité.
/// Les incidents sont retournés à l'appelant, qui doit refuser le rejeu lorsqu'ils ne sont pas traités.
/// Un événement reçu après la fin des données acquises peut manquer même si son heure d'événement est en séance.
/// </summary>
public static class EsUnscheduledInterruptionGuard
{
    private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
    private static readonly Regex _timestamp = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{9}Z$", RegexOptions.CultureInvariant);
    private static readonly Regex _contract = new(@"^[A-Za-z0-9]{1,32}$", RegexOptions.CultureInvariant);
    private static readonly Regex _sha256 = new(@"^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);

    public static IReadOnlyList<EsUnscheduledInterruption> Inspect(
        IReadOnlyList<EsReplaySession> sessions,
        string statusDirectory,
        EsStatusEvidenceManifest manifest
    ) {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentException.ThrowIfNullOrWhiteSpace(statusDirectory);
        ArgumentNullException.ThrowIfNull(manifest);
        if (sessions.Count == 0) throw new ArgumentException("Séances manquantes.", nameof(sessions));
        if (manifest.Source != EsMissingBarEvidence.SourceName ||
            manifest.StatusCoverageAssumption != EsMissingBarEvidence.RequiredCoverageAssumption ||
            manifest.Segments is null)
            throw new ArgumentException("Source ou hypothèse de couverture de statut invalide.", nameof(manifest));

        foreach (var segment in manifest.Segments)
        {
            if (segment is null || segment.ContractId is null || !_contract.IsMatch(segment.ContractId) ||
                segment.InstrumentId is null || !IsCanonicalUInt(segment.InstrumentId) ||
                !IsUtcMinute(segment.StartUtc) || !IsUtcMinute(segment.EndUtc) || segment.EndUtc <= segment.StartUtc ||
                segment.StatusSha256 is null || !_sha256.IsMatch(segment.StatusSha256))
                throw new ArgumentException("Segment de statut invalide.", nameof(manifest));
        }
        foreach (var group in manifest.Segments.GroupBy(segment => segment.ContractId, StringComparer.Ordinal))
        {
            DateTimeOffset? previousEnd = null;
            foreach (var segment in group.OrderBy(segment => segment.StartUtc))
            {
                if (previousEnd.HasValue && segment.StartUtc < previousEnd.Value)
                    throw new ArgumentException("Segments de statut dupliqués ou chevauchants.", nameof(manifest));
                previousEnd = segment.EndUtc;
            }
        }

        var assignments = new List<(EsReplaySession Session, EsStatusEvidenceSegment Segment)>();
        DateTimeOffset? previousClose = null;
        foreach (var session in sessions)
        {
            if (session is null || !IsUtcMinute(session.OpenUtc) || !IsUtcMinute(session.CloseUtc) ||
                session.CloseUtc <= session.OpenUtc || (previousClose.HasValue && session.OpenUtc < previousClose.Value))
                throw new ArgumentException("Séance UTC invalide, non ordonnée ou chevauchante.", nameof(sessions));
            var previousBreakEnd = session.OpenUtc;
            foreach (var scheduledBreak in session.Breaks ?? [])
            {
                if (scheduledBreak is null || !IsUtcMinute(scheduledBreak.StartUtc) || !IsUtcMinute(scheduledBreak.EndUtc) ||
                    scheduledBreak.StartUtc <= session.OpenUtc || scheduledBreak.EndUtc >= session.CloseUtc ||
                    scheduledBreak.EndUtc <= scheduledBreak.StartUtc || scheduledBreak.StartUtc < previousBreakEnd)
                    throw new ArgumentException("Pause UTC invalide ou chevauchante.", nameof(sessions));
                previousBreakEnd = scheduledBreak.EndUtc;
            }
            var matches = manifest.Segments.Where(segment => segment.StartUtc <= session.OpenUtc &&
                session.CloseUtc <= segment.EndUtc).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException($"Couverture de statut absente ou ambiguë pour la séance {session.OpenUtc:O}.");
            assignments.Add((session, matches[0]));
            previousClose = session.CloseUtc;
        }

        var incidents = new List<EsUnscheduledInterruption>();
        foreach (var group in assignments.GroupBy(item => item.Segment.ContractId, StringComparer.Ordinal))
        {
            var path = Path.Combine(statusDirectory, group.Key + ".csv");
            var bytes = File.ReadAllBytes(path);
            var sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (group.Any(item => !string.Equals(item.Segment.StatusSha256, sha256, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Empreinte de statut incompatible pour {group.Key}.");

            using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
            if (reader.ReadLine()?.TrimStart('\uFEFF') != Header)
                throw new InvalidDataException($"En-tête de statut invalide pour {group.Key}.");
            string? instrumentId = null;
            string? previousReceived = null;
            string? line;
            var statuses = new List<(string Received, string Event, string Action, string Reason, string Trading)>();
            while ((line = reader.ReadLine()) is not null)
            {
                var fields = line.Split(',');
                if (fields.Length != 12 || fields[2] != "18" || fields[3] != "1" || fields[11] != group.Key ||
                    !IsCanonicalUInt(fields[4]) ||
                    !IsSupportedAction(fields[5]) || !IsCanonicalUInt(fields[6]) || !IsCanonicalUInt(fields[7]) ||
                    !IsStatus(fields[8]) || !IsStatus(fields[9]) || !IsStatus(fields[10]) ||
                    (fields[5] is "1" or "3" or "8" or "9" or "10" or "12" or "13" or "15" && fields[8] == "Y") ||
                    (fields[5] == "7" && fields[8] == "N") ||
                    !IsTimestamp(fields[0]) || !IsTimestamp(fields[1]) ||
                    string.CompareOrdinal(fields[1], fields[0]) > 0 ||
                    (previousReceived is not null && string.CompareOrdinal(fields[0], previousReceived) <= 0))
                    throw new InvalidDataException($"Statut invalide ou hors ordre pour {group.Key}.");
                instrumentId ??= fields[4];
                if (instrumentId != fields[4] || group.Any(item => item.Segment.InstrumentId != fields[4]))
                    throw new InvalidDataException($"Identifiant de statut incompatible pour {group.Key}.");
                previousReceived = fields[0];
                statuses.Add((fields[0], fields[1], fields[5], fields[6], fields[8]));
            }
            if (instrumentId is null) throw new InvalidDataException($"Aucun statut pour {group.Key}.");
            foreach (var item in group)
            {
                var start = TimestampBoundary(item.Session.OpenUtc);
                var end = TimestampBoundary(item.Session.CloseUtc);
                var firstMinuteEnd = TimestampBoundary(item.Session.OpenUtc.AddMinutes(1));
                var coverageStart = TimestampBoundary(item.Segment.StartUtc);
                var coverageEnd = TimestampBoundary(item.Segment.EndUtc);
                bool InCoverage(string received) => InRange(received, coverageStart, coverageEnd);
                var hasOpening = statuses.Any(status => status.Event == start && status.Action == "7" &&
                    status.Reason == "1" && status.Trading == "Y" && InCoverage(status.Received) &&
                    string.CompareOrdinal(status.Received, firstMinuteEnd) < 0);
                var hasClosing = statuses.Any(status => status.Event == end && status.Action == "12" &&
                    status.Reason == "1" && status.Trading == "N" && InCoverage(status.Received));
                if (!hasOpening || !hasClosing)
                    throw new InvalidDataException($"Statut d'ouverture ou de clôture non établi pour la séance {item.Session.OpenUtc:O}.");

                foreach (var scheduledBreak in item.Session.Breaks ?? [])
                {
                    var breakStart = TimestampBoundary(scheduledBreak.StartUtc);
                    var breakEnd = TimestampBoundary(scheduledBreak.EndUtc);
                    var afterStart = TimestampBoundary(scheduledBreak.StartUtc.AddMinutes(1));
                    var afterEnd = TimestampBoundary(scheduledBreak.EndUtc.AddMinutes(1));
                    var hasPause = statuses.Any(status => status.Event == breakStart && status.Action == "1" &&
                        status.Reason == "1" && status.Trading == "N" && InCoverage(status.Received) &&
                        string.CompareOrdinal(status.Received, afterStart) < 0);
                    var hasResume = statuses.Any(status => status.Event == breakEnd && status.Action == "7" &&
                        status.Reason == "1" && status.Trading == "Y" && InCoverage(status.Received) &&
                        string.CompareOrdinal(status.Received, afterEnd) < 0);
                    if (!hasPause || !hasResume)
                        throw new InvalidDataException($"Statut de pause ou de reprise non établi pour {scheduledBreak.StartUtc:O}.");
                }

                bool OutsideBreaks(string time) => InRange(time, start, end) &&
                    !(item.Session.Breaks ?? []).Any(pause => InRange(time, TimestampBoundary(pause.StartUtc), TimestampBoundary(pause.EndUtc)));
                bool InBreak(string time) => (item.Session.Breaks ?? []).Any(pause =>
                    InRange(time, TimestampBoundary(pause.StartUtc), TimestampBoundary(pause.EndUtc)));
                for (var statusIndex = 0; statusIndex < statuses.Count; statusIndex++)
                {
                    var status = statuses[statusIndex];
                    var eitherDuringSession = InRange(status.Event, start, end) || InRange(status.Received, start, end);
                    var eitherOutsideBreaks = OutsideBreaks(status.Event) || OutsideBreaks(status.Received);
                    var boundary = status.Event == start || (item.Session.Breaks ?? []).Any(pause =>
                        status.Event == TimestampBoundary(pause.EndUtc));
                    var pairedBoundaryIndication = false;
                    if (boundary && statusIndex + 1 < statuses.Count)
                    {
                        var next = statuses[statusIndex + 1];
                        var boundaryTime = status.Event == start ? item.Session.OpenUtc :
                            (item.Session.Breaks ?? []).Single(pause => status.Event == TimestampBoundary(pause.EndUtc)).EndUtc;
                        pairedBoundaryIndication = status.Reason == "1" && next.Action == "7" && next.Reason == "1" && next.Trading == "Y" &&
                            next.Event == status.Event && InCoverage(status.Received) && InCoverage(next.Received) &&
                            string.CompareOrdinal(next.Received, TimestampBoundary(boundaryTime.AddMinutes(1))) < 0;
                    }
                    if ((status.Trading == "~" && eitherDuringSession) ||
                        (status.Trading == "N" && (status.Reason != "1" ? eitherDuringSession : eitherOutsideBreaks)) ||
                        (status.Trading == "Y" && (InBreak(status.Event) || InBreak(status.Received))) ||
                        (status.Action == "6" && status.Trading == "Y" && eitherDuringSession && !pairedBoundaryIndication) ||
                        (status.Action == "7" && status.Trading == "Y" && status.Reason != "1" && eitherDuringSession))
                        incidents.Add(new(group.Key, instrumentId, item.Session.OpenUtc, item.Session.CloseUtc,
                            status.Event, status.Received, status.Action, status.Reason, status.Trading, sha256));
                }
            }
        }
        return incidents;
    }

    private static bool IsUtcMinute(DateTimeOffset value) =>
        value.Offset == TimeSpan.Zero && value.Ticks % TimeSpan.TicksPerMinute == 0;

    private static bool IsStatus(string value) => value is "Y" or "N" or "~";

    private static bool IsSupportedAction(string value) => value is
        "0" or "1" or "3" or "6" or "7" or "8" or "9" or "10" or "12" or "13" or "15";

    private static bool IsCanonicalUInt(string value) =>
        uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
        value == number.ToString(CultureInfo.InvariantCulture);

    private static bool IsTimestamp(string value) => _timestamp.IsMatch(value) &&
        DateTimeOffset.TryParseExact(value[..19] + "Z", "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);

    private static string TimestampBoundary(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss'.000000000Z'", CultureInfo.InvariantCulture);

    private static bool InRange(string value, string start, string end) =>
        string.CompareOrdinal(value, start) >= 0 && string.CompareOrdinal(value, end) < 0;
}
