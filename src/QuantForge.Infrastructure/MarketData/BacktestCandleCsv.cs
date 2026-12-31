using System.Globalization;
using System.Text.RegularExpressions;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Lit des bougies terminées du format commun v1 sans combler les lacunes.</summary>
public static class BacktestCandleCsv
{
    private const string Header = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume";
    private static readonly Regex _utcTimestamp = new(
        @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// L'instrument et sa provenance sont fournis par l'appelant. Les instants doivent être UTC en Z.
    /// Les bougies ne se chevauchent pas et leurs disponibilités sont croissantes ou égales.
    /// </summary>
    public static IEnumerable<Candle> Parse(IEnumerable<string> lines, Instrument instrument)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(instrument);
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext() || rows.Current?.TrimStart('\uFEFF') != Header)
            throw new FormatException("En-tête de bougies v1 invalide.");

        DateTimeOffset? previousClose = null;
        DateTimeOffset? previousAvailable = null;
        var line = 1;
        while (rows.MoveNext())
        {
            line++;
            var fields = rows.Current?.Split(',');
            if (fields is not { Length: 8 })
                throw new FormatException($"Nombre de colonnes invalide ligne {line}.");

            DateTimeOffset Time(int column)
            {
                if (!_utcTimestamp.IsMatch(fields[column]) ||
                    !DateTimeOffset.TryParseExact(fields[column],
                        ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"],
                        CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var time))
                    throw new FormatException($"Instant UTC invalide ligne {line}.");
                return time;
            }

            decimal Price(int column)
            {
                if (!decimal.TryParse(fields[column], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
                    out var price) || price <= 0m)
                    throw new FormatException($"Prix invalide ligne {line}.");
                return price;
            }

            var start = Time(0);
            var end = Time(1);
            var available = Time(2);
            var open = Price(3);
            var high = Price(4);
            var low = Price(5);
            var close = Price(6);
            if (!long.TryParse(fields[7], NumberStyles.None, CultureInfo.InvariantCulture, out var volume) || volume < 0 ||
                end <= start || available < end || start < previousClose || available < previousAvailable ||
                low > Math.Min(open, close) || high < Math.Max(open, close))
                throw new FormatException($"Bougie invalide, dupliquée ou hors ordre ligne {line}.");

            previousClose = end;
            previousAvailable = available;
            yield return new Candle(instrument, start, end, available, open, high, low, close, volume);
        }
    }
}
