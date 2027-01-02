using System.Globalization;
using System.Text.RegularExpressions;
using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

public sealed record EsMinuteDifference(DateTimeOffset StartUtc, string Field, decimal Local, decimal Vendor);

public sealed record EsComparisonReport(
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    int LocalCount,
    int VendorCount,
    int CommonCount,
    int LocalOnlyCount,
    int VendorOnlyCount,
    int DifferentMinutes,
    IReadOnlyDictionary<string, int> DifferentFields,
    IReadOnlyDictionary<string, decimal> MaximumAbsoluteDifference,
    IReadOnlyList<EsMinuteDifference> Examples
);

/// <summary>Comparaison des minutes observées. Les absences ne sont pas interprétées comme pertes de données.</summary>
public static class EsVendorComparison
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly string[] _fields = ["open", "high", "low", "close", "volume"];

    /// <summary>Lire un export Databento OHLCV-1m CSV en points, produit avec pretty_px=true et symbol inclus.</summary>
    public static IEnumerable<Candle> ParseDatabento(
        IEnumerable<string> lines,
        string expectedSymbol,
        bool pricesInPoints
    ) {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSymbol);
        if (!pricesInPoints) throw new ArgumentException("Export en points pretty_px=true requis.", nameof(pricesInPoints));
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext()) throw new FormatException("En-tête Databento absent.");
        var headers = rows.Current.TrimStart('\uFEFF').Split(',');
        if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
            throw new FormatException("Colonnes Databento dupliquées.");
        int Column(string name)
        {
            var index = Array.IndexOf(headers, name);
            return index < 0 ? throw new FormatException($"Colonne Databento absente : {name}.") : index;
        }
        var ts = Column("ts_event");
        var rtype = Column("rtype");
        var id = Column("instrument_id");
        var symbol = Column("symbol");
        var open = Column("open");
        var high = Column("high");
        var low = Column("low");
        var close = Column("close");
        var volume = Column("volume");
        string? instrumentId = null;
        DateTimeOffset? previous = null;
        var line = 1;
        while (rows.MoveNext())
        {
            line++;
            var values = rows.Current.Split(',');
            if (values.Length != headers.Length || values.Any(value => value.Contains('"')) || values[rtype] != "33" ||
                values[symbol] != expectedSymbol || !uint.TryParse(values[id], NumberStyles.None, CultureInfo.InvariantCulture, out _))
                throw new FormatException($"Ligne Databento invalide ou contrat inattendu : {line}.");
            instrumentId ??= values[id];
            if (instrumentId != values[id]) throw new FormatException($"Instrument multiple ligne {line}.");
            if (!Regex.IsMatch(values[ts], @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:00(?:\.0{1,9})?(?:Z|\+00:00)$") ||
                !DateTimeOffset.TryParseExact(values[ts][..19] + "Z", "yyyy-MM-dd'T'HH:mm:ss'Z'",
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var start))
                throw new FormatException($"Horodatage UTC minute invalide ligne {line}.");
            if (previous is not null && start <= previous) throw new FormatException($"Minute dupliquée ou hors ordre ligne {line}.");
            decimal Price(int column)
            {
                var price = decimal.Parse(values[column], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
                return price > 0 && price % 0.25m == 0 ? price : throw new FormatException($"Prix ES hors tick ligne {line}.");
            }
            var end = start.AddMinutes(1);
            var bar = new Candle(_es, start, end, end, Price(open), Price(high), Price(low), Price(close),
                long.Parse(values[volume], NumberStyles.None, CultureInfo.InvariantCulture));
            previous = start;
            yield return bar;
        }
    }

    /// <summary>Compare les champs exacts sur l’intersection, sans créer de bougies manquantes.</summary>
    public static EsComparisonReport Compare(
        IEnumerable<Candle> localBars,
        IEnumerable<Candle> vendorBars,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc
    ) {
        ArgumentNullException.ThrowIfNull(localBars);
        ArgumentNullException.ThrowIfNull(vendorBars);
        if (startUtc.Offset != TimeSpan.Zero || endUtc.Offset != TimeSpan.Zero || endUtc <= startUtc ||
            startUtc.Ticks % TimeSpan.TicksPerMinute != 0 || endUtc.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("Bornes UTC à la minute, fin exclue, requises.");

        var local = InRange(localBars, startUtc, endUtc);
        var vendor = InRange(vendorBars, startUtc, endUtc);
        var counts = _fields.ToDictionary(field => field, _ => 0);
        var max = _fields.ToDictionary(field => field, _ => 0m);
        var examples = new List<EsMinuteDifference>();
        var common = 0;
        var differentMinutes = 0;
        foreach (var (time, left) in local)
        {
            if (!vendor.TryGetValue(time, out var right)) continue;
            common++;
            var leftValues = new[] { left.Open, left.High, left.Low, left.Close, (decimal)left.Volume };
            var rightValues = new[] { right.Open, right.High, right.Low, right.Close, (decimal)right.Volume };
            var differs = false;
            for (var i = 0; i < _fields.Length; i++)
            {
                if (leftValues[i] == rightValues[i]) continue;
                differs = true;
                counts[_fields[i]]++;
                max[_fields[i]] = Math.Max(max[_fields[i]], Math.Abs(leftValues[i] - rightValues[i]));
                if (examples.Count < 20) examples.Add(new(time, _fields[i], leftValues[i], rightValues[i]));
            }
            if (differs) differentMinutes++;
        }
        if (common == 0) throw new InvalidDataException("Aucune minute commune dans la fenêtre.");
        return new(startUtc, endUtc, local.Count, vendor.Count, common, local.Count - common,
            vendor.Count - common, differentMinutes, counts, max, examples);
    }

    private static Dictionary<DateTimeOffset, Candle> InRange(
        IEnumerable<Candle> source,
        DateTimeOffset start,
        DateTimeOffset end
    ) {
        var result = new Dictionary<DateTimeOffset, Candle>();
        DateTimeOffset? previous = null;
        foreach (var bar in source)
        {
            ArgumentNullException.ThrowIfNull(bar);
            if (bar.Instrument.Symbol != "ES" || bar.Instrument.Currency != "USD" || bar.Instrument.TickSize != 0.25m ||
                bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 || bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) ||
                previous is not null && bar.OpenTimeUtc <= previous)
                throw new ArgumentException("Bougie ES minute dupliquée, incompatible ou hors ordre.");
            previous = bar.OpenTimeUtc;
            if (bar.OpenTimeUtc >= end) break;
            if (bar.OpenTimeUtc >= start) result.Add(bar.OpenTimeUtc, bar);
        }
        return result;
    }
}
