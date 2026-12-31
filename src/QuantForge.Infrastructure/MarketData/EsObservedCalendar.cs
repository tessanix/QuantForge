using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Regroupement exploratoire des observations à 22 h UTC, sans validation de calendrier.</summary>
public static class EsObservedCalendar
{
    public static IEnumerable<EsReplayBar> Prepare(IEnumerable<Candle> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var rows = source.GetEnumerator();
        if (!rows.MoveNext()) throw new ArgumentException("Aucune minute.");
        Candle? prior = null;
        DateTimeOffset? previousEnd = null;
        DateTimeOffset? yieldedEnd = null;
        var days = 0;
        var hasNext = true;
        while (hasNext)
        {
            var first = rows.Current;
            var endDate = first.OpenTimeUtc.TimeOfDay < TimeSpan.FromHours(22)
                ? first.OpenTimeUtc.Date : first.OpenTimeUtc.Date.AddDays(1);
            var end = new DateTimeOffset(endDate.AddHours(22), TimeSpan.Zero);
            var start = end.AddDays(-1);
            var liquidation = end.AddMinutes(-80);
            var bars = new List<Candle>();
            while (hasNext && rows.Current.OpenTimeUtc < end)
            {
                var bar = rows.Current;
                if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
                    bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) ||
                    bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    bar.AvailableAtUtc != bar.CloseTimeUtc ||
                    (previousEnd.HasValue && bar.OpenTimeUtc < previousEnd))
                    throw new InvalidDataException("Minute ES invalide, dupliquée ou hors ordre.");
                if (bars.Count > 0 && bars[0].Instrument != bar.Instrument ||
                    prior is not null && prior.Instrument != bar.Instrument)
                    throw new InvalidDataException("Instrument incompatible.");
                bars.Add(bar);
                previousEnd = bar.CloseTimeUtc;
                hasNext = rows.MoveNext();
            }
            for (var i = 0; i < bars.Count; i++)
            {
                var scheduledBreak = yieldedEnd.HasValue && bars[i].OpenTimeUtc > yieldedEnd;
                yieldedEnd = bars[i].CloseTimeUtc;
                yield return new(bars[i], prior, liquidation, scheduledBreak);
            }
            prior = new Candle(first.Instrument, start, end, end, first.Open,
                bars.Max(bar => bar.High), bars.Min(bar => bar.Low), bars[^1].Close,
                checked(bars.Sum(bar => bar.Volume)));
            days++;
        }
        if (days < 2) throw new InvalidDataException("Deux journées observées requises.");
    }
}
