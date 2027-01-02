using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

public static class AlpacaMonthlyCache
{
    private static readonly TimeZoneInfo _newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly JsonSerializerOptions _json = new() { AllowDuplicateProperties = false };

    public static IEnumerable<HistoricalMinuteBar> Read(string directory, string symbol, int month)
    {
        if (string.IsNullOrWhiteSpace(symbol) || !symbol.All(char.IsAsciiLetterUpper))
            throw new ArgumentException("Symbole invalide.");
        var path = Path.Combine(directory, $"{symbol}-2023{month:00}.json");
        var first = new DateTime(2023, month, 1);
        var start = TimeZoneInfo.ConvertTimeToUtc(first, _newYork);
        var end = TimeZoneInfo.ConvertTimeToUtc(first.AddMonths(1), _newYork);
        var data = File.ReadAllBytes(path);
        var meta = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            File.ReadAllBytes(path + ".meta.json"), _json) ?? throw new InvalidDataException(path);
        string? Field(string key) => meta.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
        if (Field("symbol") != symbol || Field("feed") != "sip" || Field("adjustment") != "raw" ||
            Field("timeframe") != "1Min" || Field("start") != start.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) ||
            Field("endExclusive") != end.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) ||
            !string.Equals(Field("sha256"), Convert.ToHexString(SHA256.HashData(data)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Manifeste ou empreinte invalide : {path}");
        foreach (var bar in JsonSerializer.Deserialize<AlpacaBar[]>(data, _json) ?? throw new InvalidDataException(path))
        {
            if (bar is null || bar.StartUtc < start || bar.StartUtc >= end)
                throw new InvalidDataException($"Bougie absente ou hors mois : {path}");
            var until = bar.StartUtc.AddMinutes(1);
            yield return new HistoricalMinuteBar(symbol, bar.StartUtc, until, until,
                bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
        }
    }
}
