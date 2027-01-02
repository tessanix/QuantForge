using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

public sealed record ObservationGap(string PreviousContract, string NextContract, DateTimeOffset StartUtc, long Minutes);
public sealed record CoverageStatus(string ReceivedUtc, string EventUtc, string Action, string Trading);
public sealed record PriorStatusDiagnostic(
    string ContractId,
    DateTimeOffset MinuteUtc,
    string Kind,
    CoverageStatus? Prior,
    bool BeforeSession,
    bool LateSnapshot,
    int EqualEvents
);

public sealed record MarketCoverageReport(
    string CalendarSha256,
    string StatusManifestSha256,
    int Partitions,
    int Sessions,
    long Bars,
    long ExpectedFullMinutes,
    long FullyInside,
    long BoundaryOverlap,
    IReadOnlyList<ObservationGap> ObservationGaps,
    IReadOnlyList<PriorStatusDiagnostic> Diagnostics
) {
    public long Outside => Bars - FullyInside - BoundaryOverlap;
    public long MissingFullMinutes => ExpectedFullMinutes - FullyInside;
    public decimal? CoverageFraction => ExpectedFullMinutes == 0 ? null : (decimal)FullyInside / ExpectedFullMinutes;
    public long LongestObservationGapMinutes => ObservationGaps.Count == 0 ? 0 : ObservationGaps.Max(g => g.Minutes);
    public string CalendarAssumption => "RetrospectiveCandidate";
}

/// <summary>Inventaire rétrospectif. Les écarts bruts incluent les fermetures. Aucun signal ni remplissage.</summary>
public static class MarketCoverage
{
    private const string BarHeader = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume";
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    private sealed record Transition(string EventUtc, int Reason);
    private sealed record Pause(Transition Start, Transition End);
    private sealed record Session(string Symbol, string InstrumentId, Transition Open, Transition Close, Pause[] Breaks);
    private sealed record SourceFile(string Symbol, string Sha256);
    private sealed record Calendar(SourceFile[] SourceFiles, Session[] Sessions);
    private sealed record Partition(string RawSymbol, string InstrumentId, string Dataset, DateTimeOffset StartUtc,
        DateTimeOffset EndUtc, string NormalizedSha256, long RowCount);

    public static MarketCoverageReport Analyze(string normalizedDirectory, string statusDirectory, string calendarPath)
    {
        var calendarBytes = File.ReadAllBytes(calendarPath);
        var calendar = Read<Calendar>(calendarBytes);
        var manifestBytes = File.ReadAllBytes(Path.Combine(normalizedDirectory, "databento-status-evidence-v1.json"));
        var evidence = Read<EsStatusEvidenceManifest>(manifestBytes);
        if (evidence.Source != EsMissingBarEvidence.SourceName ||
            evidence.StatusCoverageAssumption != EsMissingBarEvidence.RequiredCoverageAssumption ||
            evidence.Segments.Count == 0 || evidence.Segments.Any(s => s is null) ||
            calendar.SourceFiles.Any(f => f is null) || calendar.Sessions.Any(s => s is null))
            throw new InvalidDataException("Calendrier ou hypothèse de statut incompatible.");

        var pending = calendar.SourceFiles.ToDictionary(f => f.Symbol, f => f.Sha256);
        var sessions = calendar.Sessions.ToLookup(s => s.Symbol);
        var gaps = new List<ObservationGap>();
        var diagnostics = new List<PriorStatusDiagnostic>();
        long bars = 0, expected = 0, inside = 0, boundary = 0;
        DateTimeOffset? previousEnd = null;
        DateTimeOffset? previousBar = null;
        string previousContract = "";
        foreach (var segment in evidence.Segments)
        {
            var symbol = segment.ContractId;
            if (symbol is null || !Regex.IsMatch(symbol, @"\AES[HMUZ][0-9]\z") ||
                !pending.Remove(symbol, out var sha) || sha != segment.StatusSha256 ||
                (previousEnd.HasValue && segment.StartUtc != previousEnd) || segment.EndUtc <= segment.StartUtc ||
                segment.StartUtc.Offset != TimeSpan.Zero || segment.EndUtc.Offset != TimeSpan.Zero ||
                !sessions.Contains(symbol))
                throw new InvalidDataException($"Segment absent, non ordonné ou incohérent pour {symbol}.");
            previousEnd = segment.EndUtc;
            var statuses = ReadStatuses(statusDirectory, segment);
            var seenEvents = new Dictionary<string, int>(StringComparer.Ordinal);
            var latestEvent = "";
            var received = 0;
            var observed = new HashSet<DateTimeOffset>();
            foreach (var start in ReadBars(normalizedDirectory, segment))
            {
                if (start <= previousBar) throw new InvalidDataException($"Bougie non ordonnée pour {symbol}.");
                if (previousBar is { } prior && start > prior.AddMinutes(1))
                    gaps.Add(new(previousContract, symbol, prior.AddMinutes(1),
                        (start - prior).Ticks / TimeSpan.TicksPerMinute - 1));
                previousBar = start;
                previousContract = symbol;
                observed.Add(start);
            }
            bars += observed.Count;
            var partial = new HashSet<DateTimeOffset>();
            var lastClose = Boundary(segment.StartUtc);
            foreach (var session in sessions[symbol])
            {
                var open = Timestamp(session.Open);
                var close = Timestamp(session.Close);
                if (segment.InstrumentId != session.InstrumentId || Earlier(open, lastClose) ||
                    !Earlier(open, close) || Earlier(Boundary(segment.EndUtc), close))
                    throw new InvalidDataException($"Séance invalide pour {symbol}.");
                lastClose = close;
                var cursor = open;
                foreach (var pause in session.Breaks)
                {
                    if (pause is null) throw new InvalidDataException("Pause absente.");
                    var begin = Timestamp(pause.Start);
                    var end = Timestamp(pause.End);
                    if (Earlier(begin, cursor) || !Earlier(begin, end) || Earlier(close, end))
                        throw new InvalidDataException($"Pause invalide pour {symbol}.");
                    CountUntil(begin);
                    if (pause.Start.Reason != 1) Diagnose(FloorMinute(begin), "UnscheduledOrUnknownBreak");
                    cursor = end;
                }
                CountUntil(close);

                void CountUntil(string end)
                {
                    if (cursor == end) return;
                    var first = FloorMinute(cursor);
                    var stop = FloorMinute(end);
                    if (Boundary(first) != cursor)
                    {
                        partial.Add(first);
                        first = first.AddMinutes(1);
                    }
                    if (Boundary(stop) != end) partial.Add(stop);
                    for (var minute = first; minute < stop; minute = minute.AddMinutes(1))
                    {
                        expected++;
                        if (observed.Contains(minute)) inside++;
                        else Diagnose(minute, "MissingFullMinute");
                    }
                }

                void Diagnose(DateTimeOffset minute, string kind)
                {
                    // Conserver les nanosecondes : un statut reçu 1 ns après la borne est déjà trop tardif.
                    var cutoff = Boundary(minute);
                    while (received < statuses.Count && !Earlier(cutoff, statuses[received].ReceivedUtc))
                    {
                        var stamp = statuses[received++].EventUtc;
                        seenEvents[stamp] = seenEvents.GetValueOrDefault(stamp) + 1;
                        if (Earlier(latestEvent, stamp)) latestEvent = stamp;
                    }
                    var last = received == 0 ? null : statuses[received - 1];
                    diagnostics.Add(new(symbol, minute, kind, last,
                        last != null && Earlier(last.EventUtc, open),
                        last != null && Earlier(last.EventUtc, latestEvent),
                        last == null ? 0 : seenEvents[last.EventUtc]));
                }
            }
            boundary += partial.Count(observed.Contains);
        }
        if (pending.Count != 0 || sessions.Count != evidence.Segments.Count)
            throw new InvalidDataException("Contrats du calendrier et des statuts différents.");
        return new(Hash(calendarBytes), Hash(manifestBytes), evidence.Segments.Count, calendar.Sessions.Length,
            bars, expected, inside, boundary, gaps, diagnostics);
    }

    private static IEnumerable<DateTimeOffset> ReadBars(string root, EsStatusEvidenceSegment segment)
    {
        var folder = Path.Combine(root, segment.ContractId);
        var partition = Read<Partition>(File.ReadAllBytes(Path.Combine(folder, "manifest.json")));
        var bytes = File.ReadAllBytes(Path.Combine(folder, "ohlcv-1m.csv"));
        if (partition.RawSymbol != segment.ContractId || partition.Dataset != "GLBX.MDP3" ||
            partition.InstrumentId != segment.InstrumentId || partition.NormalizedSha256 != Hash(bytes) ||
            partition.StartUtc != segment.StartUtc || partition.EndUtc != segment.EndUtc)
            throw new InvalidDataException($"Partition incompatible pour {segment.ContractId}.");
        using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
        if (reader.ReadLine() != BarHeader) throw new InvalidDataException("En-tête de bougies invalide.");
        long count = 0;
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split(',');
            if (fields.Length != 8 || !Minute(fields[0], out var start) || !Minute(fields[1], out var end) ||
                end != start.AddMinutes(1) || fields[2] != fields[1] ||
                start < segment.StartUtc || end > segment.EndUtc)
                throw new InvalidDataException($"Horodatage invalide pour {segment.ContractId}.");
            count++;
            yield return start;
        }
        if (count == 0 || count != partition.RowCount) throw new InvalidDataException("Nombre de bougies invalide.");
    }

    private static List<CoverageStatus> ReadStatuses(string root, EsStatusEvidenceSegment segment)
    {
        var bytes = File.ReadAllBytes(Path.Combine(root, segment.ContractId + ".csv"));
        var statuses = EsMissingBarEvidence.ReadStatuses(bytes, segment.ContractId, out var instrument);
        if (Hash(bytes) != segment.StatusSha256 || instrument != segment.InstrumentId ||
            Earlier(statuses[0].Received, Boundary(segment.StartUtc)) ||
            !Earlier(statuses[^1].Received, Boundary(segment.EndUtc)))
            throw new InvalidDataException($"Flux de statuts incompatible pour {segment.ContractId}.");
        return statuses.Select(s => new CoverageStatus(s.Received, s.Event, s.Action, s.Trading)).ToList();
    }

    private static T Read<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, _json) ?? throw new InvalidDataException("Document vide.");

    private static bool Minute(string text, out DateTimeOffset value) =>
        DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm':00Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out value);

    private static string Boundary(DateTimeOffset time) =>
        time.ToString("yyyy-MM-dd'T'HH:mm:ss'.000000000Z'", CultureInfo.InvariantCulture);

    private static bool ValidTime(string text) => text.Length == 30 && text[19] == '.' && text[29] == 'Z' &&
        text.AsSpan(20, 9).IndexOfAnyExceptInRange('0', '9') < 0 &&
        DateTimeOffset.TryParseExact(text[..19], "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out _);

    private static string Timestamp(Transition transition) => ValidTime(transition.EventUtc)
        ? transition.EventUtc : throw new InvalidDataException("Horodatage de transition invalide.");

    private static DateTimeOffset FloorMinute(string text) =>
        DateTimeOffset.ParseExact(text[..16], "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    private static bool Earlier(string left, string right) => string.CompareOrdinal(left, right) < 0;
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
