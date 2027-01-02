using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Échéance utilisée sur un intervalle UTC de début inclus et fin exclue.</summary>
public sealed record EsOhlcvContractSegment(string ContractId, DateTimeOffset StartUtc, DateTimeOffset EndUtc);

/// <summary>Empreintes des octets utilisés ; elles attestent leur cohérence locale, pas leur authenticité.</summary>
public sealed record EsOhlcvPartitionProof(string ContractId, string InstrumentId, string ManifestSha256,
    string SourceSha256, string NormalizedSha256, long RowCount);

/// <summary>Bougies effectivement contrôlées et empreintes des fichiers consultés.</summary>
public sealed record EsOhlcvProvenanceResult(IReadOnlyList<Candle> Candles, string ReplaySha256,
    IReadOnlyList<EsOhlcvPartitionProof> Partitions);

/// <summary>Rattache chaque ligne du rejeu à la partition et à l'échéance déclarées.</summary>
public static class EsOhlcvProvenance
{
    private const string NormalizedHeader = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume";
    private const string RawHeader = "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol";
    private static readonly Regex _contract = new(@"^ES[HMUZ][0-9]$", RegexOptions.CultureInvariant);
    private static readonly Regex _rawTime = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:00\.000000000Z$", RegexOptions.CultureInvariant);
    private static readonly UTF8Encoding _utf8 = new(false, true);
    private static readonly string[] _manifestKeys = ["format", "instrument", "rootSymbol", "rawSymbol", "assetClass", "exchange", "currency", "priceUnit", "tickSize", "volumeUnit", "interval", "source", "dataset", "publisherId", "instrumentId", "adjustment", "startUtc", "endUtc", "availabilityAssumption", "sourceTimestamp", "sourceSha256", "normalizedSha256", "rowCount", "conversion"];

    /// <summary>
    /// Compare toutes les lignes de chaque partition à la source puis le rejeu à la sélection exacte
    /// des séances et échéances. Les sources et le statut sont supposés authentiques et complets.
    /// </summary>
    public static EsOhlcvProvenanceResult ValidateAndRead(
        string replayPath,
        string normalizedRoot,
        string rawRoot,
        IReadOnlyList<EsReplaySession> sessions,
        IReadOnlyList<EsOhlcvContractSegment> segments,
        EsStatusEvidenceManifest statusManifest
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(replayPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawRoot);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(statusManifest);
        if (sessions.Count == 0 || segments.Count == 0 || statusManifest.Segments is null)
            throw new InvalidDataException("Séances, échéances et statuts requis.");
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            if (segment is null || segment.ContractId is null || !_contract.IsMatch(segment.ContractId) ||
                segment.StartUtc.Offset != TimeSpan.Zero || segment.EndUtc.Offset != TimeSpan.Zero ||
                segment.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 || segment.EndUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                segment.StartUtc >= segment.EndUtc || (i > 0 && segments[i - 1].EndUtc != segment.StartUtc))
                throw new InvalidDataException("Échéances invalides ou discontinues.");
        }
        for (var i = 0; i < sessions.Count; i++)
        {
            var session = sessions[i];
            if (session is null || session.OpenUtc.Offset != TimeSpan.Zero || session.CloseUtc.Offset != TimeSpan.Zero ||
                session.OpenUtc >= session.CloseUtc || (i > 0 && sessions[i - 1].CloseUtc > session.OpenUtc) ||
                segments.Count(segment => segment.StartUtc <= session.OpenUtc && session.CloseUtc <= segment.EndUtc) != 1)
                throw new InvalidDataException("Séance invalide ou non couverte par une échéance unique.");
        }

        var replayBytes = File.ReadAllBytes(replayPath);
        var replayLines = Lines(replayBytes).ToArray();
        var candles = BacktestCandleCsv.Parse(replayLines, new Instrument("ES", "CME", "USD", 0.25m)).ToArray();
        var replayIndex = 1;
        var proofs = new List<EsOhlcvPartitionProof>();
        foreach (var segment in segments)
        {
            var selectedSessions = sessions.Where(s => segment.StartUtc <= s.OpenUtc && s.CloseUtc <= segment.EndUtc).ToArray();
            if (selectedSessions.Length == 0) continue;
            var directory = Path.Combine(normalizedRoot, segment.ContractId);
            var manifestBytes = File.ReadAllBytes(Path.Combine(directory, "manifest.json"));
            var manifest = ParseManifest(manifestBytes, segment.ContractId);
            if (selectedSessions.Any(s => s.OpenUtc < manifest.Start || s.CloseUtc > manifest.End))
                throw new InvalidDataException($"Couverture OHLCV insuffisante : {segment.ContractId}.");
            foreach (var session in selectedSessions)
            {
                var matching = statusManifest.Segments.Where(s => s is not null &&
                    s.StartUtc <= session.OpenUtc && session.CloseUtc <= s.EndUtc).ToArray();
                if (matching.Length != 1 || matching[0].ContractId != segment.ContractId || matching[0].InstrumentId != manifest.InstrumentId)
                    throw new InvalidDataException($"Identité OHLCV et statut incohérente : {segment.ContractId}.");
            }
            var rawBytes = File.ReadAllBytes(Path.Combine(rawRoot, segment.ContractId + ".csv"));
            var normalizedBytes = File.ReadAllBytes(Path.Combine(directory, "ohlcv-1m.csv"));
            var rawHash = Sha(rawBytes);
            var normalizedHash = Sha(normalizedBytes);
            if (rawHash != manifest.SourceSha || normalizedHash != manifest.NormalizedSha)
                throw new InvalidDataException($"Empreinte OHLCV incorrecte : {segment.ContractId}.");
            using var raw = Lines(rawBytes).GetEnumerator();
            using var normalized = Lines(normalizedBytes).GetEnumerator();
            if (!raw.MoveNext() || raw.Current != RawHeader || !normalized.MoveNext() || normalized.Current != NormalizedHeader)
                throw new InvalidDataException("En-tête OHLCV invalide.");
            long count = 0;
            DateTimeOffset? previous = null;
            var sessionIndex = 0;
            var closingBoundaries = selectedSessions.Select(s => s.CloseUtc).ToHashSet();
            while (raw.MoveNext())
            {
                if (!normalized.MoveNext()) throw new InvalidDataException("Ligne normalisée absente.");
                var fields = raw.Current.Split(',');
                if (fields.Length != 10 || !_rawTime.IsMatch(fields[0]) || fields[1] != "33" || fields[2] != "1" ||
                    fields[3] != manifest.InstrumentId || fields[9] != segment.ContractId ||
                    !DateTimeOffset.TryParseExact(fields[0], "yyyy-MM-dd'T'HH:mm:ss.000000000'Z'", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time) ||
                    time < manifest.Start || time >= manifest.End || (previous.HasValue && time <= previous.Value))
                    throw new InvalidDataException($"Identité ou chronologie source invalide : {segment.ContractId}.");
                var prices = new decimal[4];
                for (var price = 0; price < prices.Length; price++)
                {
                    if (!decimal.TryParse(fields[price + 4], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out prices[price]) ||
                        prices[price] <= 0m || prices[price] % 0.25m != 0m)
                        throw new InvalidDataException($"Prix ou pas ES invalide : {segment.ContractId}, {fields[0]}.");
                }
                if (prices[2] > Math.Min(prices[0], prices[3]) || prices[1] < Math.Max(prices[0], prices[3]) ||
                    !long.TryParse(fields[8], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                    throw new InvalidDataException($"OHLCV source invalide : {segment.ContractId}, {fields[0]}.");
                var start = time.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
                var end = time.AddMinutes(1).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
                var expected = string.Join(',', [start, end, end, fields[4], fields[5], fields[6], fields[7], fields[8]]);
                if (normalized.Current != expected)
                    throw new InvalidDataException($"Normalisation différente de la source : {segment.ContractId}, {start}.");
                previous = time;
                count++;
                if (closingBoundaries.Contains(time))
                    throw new InvalidDataException($"Bougie source à la frontière de fermeture : {segment.ContractId}, {start}.");
                while (sessionIndex < selectedSessions.Length && selectedSessions[sessionIndex].CloseUtc <= time) sessionIndex++;
                if (sessionIndex == selectedSessions.Length) continue;
                var session = selectedSessions[sessionIndex];
                if (time < session.OpenUtc || time >= session.CloseUtc) continue;
                if ((session.Breaks ?? []).Any(pause => pause.StartUtc <= time && time < pause.EndUtc))
                    throw new InvalidDataException($"Bougie source pendant une pause déclarée : {segment.ContractId}, {start}.");
                if (replayIndex >= replayLines.Length || replayLines[replayIndex++] != expected)
                    throw new InvalidDataException($"Rejeu différent des partitions : {segment.ContractId}, {start}.");
            }
            if (normalized.MoveNext() || count != manifest.RowCount)
                throw new InvalidDataException($"Nombre de lignes OHLCV incorrect : {segment.ContractId}.");
            proofs.Add(new EsOhlcvPartitionProof(segment.ContractId, manifest.InstrumentId, Sha(manifestBytes), rawHash, normalizedHash, count));
        }
        if (replayIndex != replayLines.Length) throw new InvalidDataException("Le rejeu contient des lignes supplémentaires ou hors séance.");
        return new EsOhlcvProvenanceResult(candles, Sha(replayBytes), proofs);
    }

    private static Manifest ParseManifest(byte[] bytes, string contract)
    {
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Manifeste OHLCV invalide.");
        var names = root.EnumerateObject().Select(property => property.Name).ToArray();
        if (names.Length != _manifestKeys.Length || names.Distinct(StringComparer.Ordinal).Count() != names.Length ||
            _manifestKeys.Any(key => !names.Contains(key, StringComparer.Ordinal)))
            throw new InvalidDataException("Champs de manifeste OHLCV absents, inconnus ou dupliqués.");
        string Value(string key) => root.GetProperty(key).GetString() ?? throw new InvalidDataException($"Champ {key} absent.");
        void Require(string key, string expected)
        {
            if (Value(key) != expected) throw new InvalidDataException($"Champ {key} inattendu : {contract}.");
        }
        Require("format", "qf.ohlcv-csv.v1"); Require("instrument", "CME:" + contract); Require("rootSymbol", "ES");
        Require("rawSymbol", contract); Require("assetClass", "future"); Require("exchange", "CME");
        Require("currency", "USD"); Require("priceUnit", "index_point"); Require("tickSize", "0.25");
        Require("volumeUnit", "contracts"); Require("interval", "PT1M"); Require("source", "Databento");
        Require("dataset", "GLBX.MDP3"); Require("adjustment", "none");
        Require("availabilityAssumption", "bar_close_assumed_not_vendor_verified");
        Require("sourceTimestamp", "minute_start_utc"); Require("conversion", "normaliser-databento-es-v1");
        if (root.GetProperty("publisherId").GetInt32() != 1 || !root.GetProperty("rowCount").TryGetInt64(out var count) || count <= 0 ||
            !uint.TryParse(Value("instrumentId"), NumberStyles.None, CultureInfo.InvariantCulture, out _))
            throw new InvalidDataException("Identité ou nombre de lignes invalide.");
        DateTimeOffset Time(string key)
        {
            if (!DateTimeOffset.TryParseExact(Value(key), "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time) || time.Ticks % TimeSpan.TicksPerMinute != 0)
                throw new InvalidDataException($"Borne de manifeste invalide : {key}.");
            return time;
        }
        var start = Time("startUtc"); var end = Time("endUtc");
        if (start >= end) throw new InvalidDataException("Bornes OHLCV invalides.");
        return new Manifest(Value("instrumentId"), start, end, Value("sourceSha256"), Value("normalizedSha256"), count);
    }

    private static IEnumerable<string> Lines(byte[] bytes)
    {
        using var reader = new StringReader(_utf8.GetString(bytes));
        string? line;
        while ((line = reader.ReadLine()) is not null) yield return line;
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private sealed record Manifest(string InstrumentId, DateTimeOffset Start, DateTimeOffset End,
        string SourceSha, string NormalizedSha, long RowCount);
}
