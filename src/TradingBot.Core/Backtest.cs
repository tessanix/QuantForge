using System.Globalization;

namespace TradingBot.Core;

public sealed record BacktestOptions(decimal InitialUsd, decimal UsdPerEur, decimal FixedRoundTripUsd,
    decimal RoundTripBps, decimal DailyLossEur, decimal WeeklyLossEur, decimal DrawdownFraction);

public sealed record HistoryRow(DateOnly Date, string Symbol, decimal Open, decimal High, decimal Low,
    decimal Close, long Volume, long OpeningVolume, decimal[] Prices)
{
    public static IEnumerable<HistoryRow> Parse(IEnumerable<string> lines)
    {
        using var rows = lines.GetEnumerator();
        if (!rows.MoveNext() || rows.Current != "date,symbol,open,high,low,close,volume,openingVolume,p1,p2,p3,p4,p5")
            throw new ArgumentException("En-tête CSV attendu dans le format history-demo.");
        while (rows.MoveNext())
        {
            var fields = rows.Current.Split(',');
            if (fields.Length != 13) throw new ArgumentException("Ligne CSV incomplète.");
            decimal Price(int i) => decimal.Parse(fields[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            yield return new(DateOnly.ParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                fields[1], Price(2), Price(3), Price(4), Price(5),
                long.Parse(fields[6], CultureInfo.InvariantCulture), long.Parse(fields[7], CultureInfo.InvariantCulture),
                Enumerable.Range(8, 5).Select(Price).ToArray());
        }
    }
}

public sealed record BacktestReport(OrbSettings Strategy, BacktestOptions Options,
    int WarmupDays, decimal FinalUsd, Performance Metrics, List<SessionReport> Sessions);

public static class Backtest
{
    private static readonly int[] Times = [360, 900, 3660, 12600, 23100];

    public static BacktestReport Run(OrbSettings settings, BacktestOptions options, IEnumerable<HistoryRow> source)
    {
        settings.Validate();
        if (settings.OpeningMinutes != 5 || options.InitialUsd <= 0)
            throw new ArgumentException("Historique synthétique réservé aux bougies de cinq minutes et au capital positif.");
        var equity = options.InitialUsd;
        var guard = new LossGuard(equity, options.UsdPerEur, options.DailyLossEur,
            options.WeeklyLossEur, options.DrawdownFraction);
        var history = new Dictionary<string, DailyHistory>(StringComparer.Ordinal);
        var sessions = new List<SessionReport>();
        var rows = source.ToArray();
        if (rows.Zip(rows.Skip(1)).Any(p => p.First.Date > p.Second.Date))
            throw new ArgumentException("Les séances doivent être chronologiques.");
        var count = 0;
        foreach (var group in rows.GroupBy(r => r.Date))
        {
            var day = group.OrderBy(r => r.Symbol, StringComparer.Ordinal).ToArray();
            if (group.Key.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
                day.Select(r => r.Symbol).Distinct().Count() != day.Length)
                throw new ArgumentException($"Doublon ou week-end le {group.Key}.");
            foreach (var r in day)
            {
                if (string.IsNullOrWhiteSpace(r.Symbol) || r.Symbol.Trim().ToUpperInvariant() != r.Symbol ||
                    r.Volume < r.OpeningVolume || r.OpeningVolume <= 0 ||
                    r.Low > Math.Min(r.Open, r.Close) || r.High < Math.Max(r.Open, r.Close) ||
                    r.Prices is not { Length: 5 } || r.Prices.Concat([r.Open,r.High,r.Low,r.Close])
                        .Any(p => p <= 0 || p % 0.01m != 0))
                    throw new ArgumentException($"Données invalides le {group.Key} pour {r.Symbol}.");
                if (count == 0) history.Add(r.Symbol, new DailyHistory(settings.LookbackSessions));
                if (!history.ContainsKey(r.Symbol)) throw new ArgumentException("Univers synthétique variable.");
            }
            if (history.Count != day.Length) throw new ArgumentException("Symbole manquant.");

            if (history.Values.All(h => h.IsReady))
            {
                var openings = day.Select(r =>
                {
                    var h = history[r.Symbol];
                    return new OpeningSample(r.Symbol, 0.01m, r.Open, r.High, r.Low, r.Close, r.OpeningVolume,
                        h.MeanOpeningVolume, h.MeanDailyVolume, h.AtrUsd, 0);
                }).ToArray();
                var quotes = Times.SelectMany((seconds, i) =>
                    day.Select(r => new QuoteSample(seconds, r.Symbol, r.Prices[i]))).ToArray();
                var scenario = new SyntheticDay(group.Key, new TimeOnly(16, 0), 5, settings.LookbackSessions,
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
}
