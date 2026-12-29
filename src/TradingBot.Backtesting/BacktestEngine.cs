using TradingBot.Core.Market;

using TradingBot.Core;

namespace TradingBot.Backtesting;

public sealed record BacktestOptions(decimal InitialUsd, decimal UsdPerEur, decimal FixedRoundTripUsd,
    decimal RoundTripBps, decimal DailyLossEur, decimal WeeklyLossEur, decimal DrawdownFraction);

public sealed record BacktestReport(OpeningRangeBreakoutSettings Strategy, BacktestOptions Options,
    int WarmupDays, decimal FinalUsd, Performance Metrics, List<SessionReport> Sessions);

public static class BacktestEngine
{

    public static BacktestReport Run(OpeningRangeBreakoutSettings settings, BacktestOptions options, IEnumerable<HistoryRow> source,
        SessionSchedule schedule)
    {
        settings.Validate();
        if (settings.OpeningMinutes != schedule.RangeMinutes || schedule.SecondsFromOpen.Count == 0 ||
            schedule.SecondsFromOpen[0] < schedule.RangeMinutes * 60 ||
            schedule.SecondsFromOpen.Zip(schedule.SecondsFromOpen.Skip(1)).Any(p => p.First >= p.Second) || options.InitialUsd <= 0)
            throw new ArgumentException("Horaires incompatibles ou capital invalide.");
        var equity = options.InitialUsd;
        var guard = new LossLimitMonitor(equity, options.UsdPerEur, options.DailyLossEur,
            options.WeeklyLossEur, options.DrawdownFraction);
        var history = new Dictionary<string, DailyMarketHistory>(StringComparer.Ordinal);
        var sessions = new List<SessionReport>();
        var rows = source.ToArray();
        if (rows.Zip(rows.Skip(1)).Any(p => p.First.Date > p.Second.Date))
            throw new ArgumentException("Les séances doivent être chronologiques.");
        var count = 0;
        foreach (var group in rows.GroupBy(r => r.Date))
        {
            var day = group.OrderBy(r => r.Symbol, StringComparer.Ordinal).ToArray();
            RegisterAndValidateDay(group.Key, day, history, count == 0, settings.LookbackSessions, schedule.SecondsFromOpen.Count);

            if (history.Values.All(h => h.IsReady))
            {
                var openings = day.Select(r =>
                {
                    var h = history[r.Symbol];
                    return new SyntheticOpeningData(r.Symbol, r.TickUsd, r.Open, r.High, r.Low, r.Close, r.OpeningVolume,
                        h.MeanOpeningVolume, h.MeanDailyVolume, h.AtrUsd, 0);
                }).ToArray();
                var quotes = schedule.SecondsFromOpen.SelectMany((seconds, i) =>
                    day.Select(r => new SyntheticPriceEvent(seconds, r.Symbol, r.Prices[i]))).ToArray();
                var scenario = new SyntheticDay(group.Key, schedule.CloseNewYork, schedule.RangeMinutes, settings.LookbackSessions,
                    equity, options.UsdPerEur, options.FixedRoundTripUsd, options.RoundTripBps, openings, quotes);
                guard.BeginDay(group.Key, equity);
                var report = SyntheticSession.Run(settings, scenario, guard);
                sessions.Add(report);
                // The next supplied session is the next settlement day in this fixture.
                equity = report.AvailableCashUsd + report.UnsettledUsd;
            }

            // Today's total volume, extrema and last print enter only tomorrow's indicators.
            foreach (var r in day)
                history[r.Symbol].Add(r.Date, Math.Max(r.High, r.Prices.Max()), Math.Min(r.Low, r.Prices.Min()),
                    r.Prices[^1], r.Volume, r.OpeningVolume);
            count++;
        }
        if (sessions.Count == 0) throw new ArgumentException("Historique insuffisant après amorçage.");
        return new(settings, options, count - sessions.Count, equity, Performance.Calculate(sessions), sessions);
    }

    private static void RegisterAndValidateDay(DateOnly date, HistoryRow[] day,
        Dictionary<string, DailyMarketHistory> history, bool firstDay, int lookback, int sampleCount)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            day.Select(r => r.Symbol).Distinct().Count() != day.Length)
            throw new ArgumentException($"Doublon ou week-end le {date}.");
        foreach (var r in day)
        {
            if (string.IsNullOrWhiteSpace(r.Symbol) || r.Symbol.Trim().ToUpperInvariant() != r.Symbol ||
                r.Volume < r.OpeningVolume || r.OpeningVolume <= 0 ||
                r.Low > Math.Min(r.Open, r.Close) || r.High < Math.Max(r.Open, r.Close) ||
                r.TickUsd <= 0 || r.Prices.Length != sampleCount || r.Prices.Concat([r.Open, r.High, r.Low, r.Close])
                    .Any(p => p <= 0 || p % r.TickUsd != 0))
                throw new ArgumentException($"Données invalides le {date} pour {r.Symbol}.");
            if (firstDay) history.Add(r.Symbol, new DailyMarketHistory(lookback));
            if (!history.ContainsKey(r.Symbol)) throw new ArgumentException("Univers synthétique variable.");
        }
        if (history.Count != day.Length) throw new ArgumentException("Symbole manquant.");
    }
}
