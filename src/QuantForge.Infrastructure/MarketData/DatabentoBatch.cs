using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

public sealed record BatchSummary(int Contracts, long Bars, int StatusMessages);

public static class DatabentoBatch
{
    private const string Evidence = "databento-status-evidence-v1.json";
    private sealed record Request(string Symbol, string Start, string End, decimal? EstimatedUsd = null);
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        NewLine = "\r\n"
    };

    public static BatchSummary Validate(string requests, string raw, string normalized) =>
        Process(requests, raw, normalized, false);

    public static BatchSummary Normalize(string requests, string raw, string destination)
    {
        var target = Path.GetFullPath(Path.TrimEndingDirectorySeparator(destination));
        if (Path.Exists(target)) throw new IOException("Destination déjà occupée.");
        // Publication du lot complet par renommage, sans remplacement.
        var staging = Directory.CreateDirectory(target + ".partial-" + Guid.NewGuid().ToString("N"));
        try
        {
            var summary = Process(requests, raw, staging.FullName, true);
            Directory.Move(staging.FullName, target);
            return summary;
        }
        finally
        {
            if (Directory.Exists(staging.FullName)) staging.Delete(true);
        }
    }

    private static BatchSummary Process(
        string requests,
        string raw,
        string normalized,
        bool publish
    ) {
        var plan = JsonSerializer.Deserialize<Request[]>(File.ReadAllText(requests), _json);
        if (plan is not { Length: > 0 }) throw new InvalidDataException("Aucune partition.");
        var contracts = new HashSet<string>();
        var segments = new List<object>();
        long bars = 0;
        var messages = 0;
        DateTimeOffset? previous = null;
        foreach (var request in plan)
        {
            if (request?.Symbol is not { } symbol || !Regex.IsMatch(symbol, @"\AES[HMUZ][0-9]\z") ||
                !contracts.Add(symbol))
                throw new InvalidDataException("Contrat ES absent, invalide ou dupliqué.");
            var start = Boundary(request.Start);
            var end = Boundary(request.End);
            if (start >= end || previous.HasValue && previous != start)
                throw new InvalidDataException($"Segment discontinu ou inversé pour {symbol}.");
            previous = end;
            var partition = DatabentoNormalization.ConvertPartition(
                Path.Combine(raw, "ohlcv-1m", symbol + ".csv"), symbol, start, end);
            var bytes = File.ReadAllBytes(Path.Combine(raw, "status", symbol + ".csv"));
            var statuses = EsMissingBarEvidence.ReadStatuses(bytes, symbol, out var instrument);
            // Un instantané initial peut décrire un événement antérieur à la fenêtre.
            if (instrument != partition.InstrumentId ||
                string.CompareOrdinal(statuses[0].Received, request.Start[..19] + ".000000000Z") < 0 ||
                string.CompareOrdinal(statuses[^1].Received, request.End[..19] + ".000000000Z") >= 0)
                throw new InvalidDataException($"Statuts incompatibles pour {symbol}.");
            messages += statuses.Count;
            bars += partition.RowCount;
            segments.Add(new
            {
                contractId = symbol, instrumentId = instrument, startUtc = request.Start, endUtc = request.End,
                statusSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes))
            });
            var folder = Path.Combine(normalized, symbol);
            if (publish) Directory.CreateDirectory(folder);
            CheckOrWrite(Path.Combine(folder, "ohlcv-1m.csv"), partition.Bars, publish);
            CheckOrWrite(Path.Combine(folder, "manifest.json"), partition.Manifest, publish);
        }
        var evidence = new
        {
            source = EsMissingBarEvidence.SourceName,
            statusCoverageAssumption = EsMissingBarEvidence.RequiredCoverageAssumption,
            segments
        };
        CheckOrWrite(Path.Combine(normalized, Evidence),
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evidence, _json) + "\r\n"), publish);
        return new(plan.Length, bars, messages);
    }

    private static DateTimeOffset Boundary(string value) =>
        DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm':00Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var time)
            ? time : throw new InvalidDataException("Borne UTC à la minute attendue.");

    private static void CheckOrWrite(string path, byte[] bytes, bool publish)
    {
        if (publish)
        {
            using var stream = new FileStream(path, FileMode.CreateNew);
            stream.Write(bytes);
        }
        else if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
            throw new InvalidDataException($"Divergence avec la source pour {path}.");
    }
}
