using System.Globalization;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure;

public static class DemoCsv
{
    public static SessionSchedule Schedule { get; } = new(5, new TimeOnly(16, 0),
        [360, 900, 3660, 12600, 23100]);

    public static IEnumerable<HistoryRow> Parse(IEnumerable<string> lines)
    {
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext() || rows.Current != "date,symbol,open,high,low,close,volume,openingVolume,p1,p2,p3,p4,p5")
            throw new ArgumentException("En-tête CSV attendu dans le format history-demo.");
        while (rows.MoveNext())
        {
            var fields = rows.Current.Split(',');
            if (fields.Length != 13) throw new ArgumentException("Ligne CSV incomplète.");

            decimal Price(int i)
            {
                return decimal.Parse(fields[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            }

            yield return new HistoryRow(DateOnly.ParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                fields[1], Price(2), Price(3), Price(4), Price(5),
                long.Parse(fields[6], CultureInfo.InvariantCulture),
                long.Parse(fields[7], CultureInfo.InvariantCulture),
                Enumerable.Range(8, 5).Select(Price).ToArray(), 0.01m);
        }
    }
}