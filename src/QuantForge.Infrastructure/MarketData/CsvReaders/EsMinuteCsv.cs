using System.Globalization;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Archive ES à six colonnes. Disponibilité supposée à la fin de chaque minute.</summary>
public static class EsMinuteCsv
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);

    public static IEnumerable<Candle> Parse(IEnumerable<string> lines, TimeZoneInfo sourceZone, bool timestampIsEnd)
    {
        ArgumentNullException.ThrowIfNull(sourceZone);
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext() || rows.Current != "datetime;open;high;low;close;volume")
            throw new FormatException("En-tête ES à six colonnes attendu.");

        DateTimeOffset? previousEnd = null;
        var line = 1;
        while (rows.MoveNext())
        {
            line++;
            var fields = rows.Current.Split(';');
            if (fields.Length != 6 ||
                !DateTime.TryParseExact(fields[0], "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ||
                time.Ticks % TimeSpan.TicksPerMinute != 0 ||
                sourceZone.IsInvalidTime(time) || sourceZone.IsAmbiguousTime(time))
                throw new FormatException($"Minute ES invalide ou ambiguë ligne {line}.");

            var utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(time, sourceZone));
            var start = timestampIsEnd ? utc.AddMinutes(-1) : utc;
            if (start < previousEnd)
                throw new FormatException($"Minute ES dupliquée ou hors ordre ligne {line}.");

            decimal Price(int column) =>
                decimal.Parse(fields[column], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

            var end = start.AddMinutes(1);
            yield return new Candle(_es, start, end, end, Price(1), Price(2), Price(3), Price(4),
                long.Parse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture));
            previousEnd = end;
        }
    }
}
