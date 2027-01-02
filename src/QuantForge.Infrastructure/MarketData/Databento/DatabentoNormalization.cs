using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

public sealed record DatabentoPartition(byte[] Bars, byte[] Manifest, string InstrumentId, int RowCount);

/// <summary>Partition ES GLBX.MDP3. Les minutes absentes restent absentes. Disponibilité supposée à la clôture.</summary>
public static class DatabentoNormalization
{
    private const string Header = "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol";
    private const string RawMinute = "yyyy-MM-dd'T'HH:mm':00.000000000Z'";
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true, NewLine = "\r\n" };

    public static DatabentoPartition ConvertPartition(
        string rawPath,
        string symbol,
        DateTimeOffset start,
        DateTimeOffset end
    ) {
        if (!Regex.IsMatch(symbol, @"\AES[HMUZ][0-9]\z") || start >= end ||
            !IsUtcMinute(start) || !IsUtcMinute(end))
            throw new InvalidDataException("Contrat ES ou bornes UTC invalides.");

        var raw = File.ReadAllBytes(rawPath);
        using var reader = new StringReader(new UTF8Encoding(false, true).GetString(raw));
        if (reader.ReadLine() != Header) throw new InvalidDataException($"En-tête OHLCV invalide pour {symbol}.");
        var output = new StringBuilder("open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume\r\n");
        var count = 0;
        string? instrumentId = null;
        var earliest = start;
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split(',');
            if (fields.Length != 10 || fields[1] != "33" || fields[2] != "1" || fields[9] != symbol ||
                (instrumentId is not null && fields[3] != instrumentId) ||
                !uint.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                throw new InvalidDataException($"{symbol}, ligne {count + 2} : identité OHLCV invalide.");
            instrumentId = fields[3];
            if (!DateTimeOffset.TryParseExact(fields[0], RawMinute, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time) ||
                time < earliest || time >= end)
                throw new InvalidDataException($"{symbol}, ligne {count + 2} : minute hors fenêtre ou ordre invalide.");
            if (!ValidBar(fields))
                throw new InvalidDataException($"{symbol}, ligne {count + 2} : prix, pas ES ou volume invalide.");

            earliest = time.AddMinutes(1);
            var close = Utc(earliest);
            output.Append(Utc(time)).Append(',').Append(close).Append(',').Append(close).Append(',')
                .Append(string.Join(",", fields, 4, 5)).Append("\r\n");
            count++;
        }

        if (instrumentId is null) throw new InvalidDataException($"Partition vide pour {symbol}.");
        var bars = Encoding.UTF8.GetBytes(output.ToString());
        var manifest = new
        {
            format = "qf.ohlcv-csv.v1",
            instrument = $"CME:{symbol}",
            rootSymbol = "ES",
            rawSymbol = symbol,
            assetClass = "future",
            exchange = "CME",
            currency = "USD",
            priceUnit = "index_point",
            tickSize = "0.25",
            volumeUnit = "contracts",
            interval = "PT1M",
            source = "Databento",
            dataset = "GLBX.MDP3",
            publisherId = 1,
            instrumentId,
            adjustment = "none",
            startUtc = Utc(start),
            endUtc = Utc(end),
            availabilityAssumption = "bar_close_assumed_not_vendor_verified",
            sourceTimestamp = "minute_start_utc",
            sourceSha256 = Convert.ToHexStringLower(SHA256.HashData(raw)),
            normalizedSha256 = Convert.ToHexStringLower(SHA256.HashData(bars)),
            rowCount = count,
            conversion = "normaliser-databento-es-v1"
        };
        var metadata = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, _json) + "\r\n");
        return new DatabentoPartition(bars, metadata, instrumentId, count);
    }

    private static bool IsUtcMinute(DateTimeOffset value) =>
        value.Offset == TimeSpan.Zero && value.Ticks % TimeSpan.TicksPerMinute == 0;

    private static string Utc(DateTimeOffset time) =>
        time.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static bool ValidBar(string[] fields)
    {
        Span<decimal> prices = stackalloc decimal[4];
        for (var index = 0; index < prices.Length; index++)
        {
            var text = fields[index + 4];
            var point = text.IndexOf('.');
            if (point <= 0 || point == text.Length - 1 || text.Length > 29 ||
                !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out prices[index]) ||
                prices[index] <= 0m || prices[index] % 0.25m != 0m)
                return false;
        }
        return prices[1] >= Math.Max(prices[0], prices[3]) && prices[2] <= Math.Min(prices[0], prices[3]) &&
            long.TryParse(fields[8], NumberStyles.None, CultureInfo.InvariantCulture, out _);
    }
}
