using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record StrategyRun(IntradayPlan? Plan, BacktestReport Report);

public sealed record HistoricalUniverse(string[] Symbols, int FirstMonth, int LastMonth);

public static class HistoricalReplay
{
    private const int SessionMinutes = 390;
    private const int RangeMinutes = 5;
    private const int FirstSample = RangeMinutes + 1;
    private static readonly TimeOnly _close = new(16, 0);

    public static BacktestReport Run(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        string symbol,
        IEnumerable<HistoricalMinuteBar> bars
    ) {
        if (settings.OpeningMinutes != RangeMinutes)
            throw new ArgumentException("Le pilote historique exige une plage initiale de cinq minutes.");

        var byDate = bars.ToLookup(b => DateOnly.FromDateTime(b.Start.UtcDateTime));
        var rows = new List<HistoryRow>();
        for (var date = new DateOnly(2023, 3, 1); date.Month == 3; date = date.AddDays(1))
        {
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            rows.Add(BuildRow(date, symbol, byDate[date]));
        }

        var seconds = Enumerable.Range(FirstSample, SessionMinutes - FirstSample).Select(m => m * 60).ToArray();
        return BacktestEngine.Run(settings, options, rows, new SessionSchedule(RangeMinutes, _close, seconds));
    }

    public static BacktestReport Run2023(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        HistoricalUniverse universe,
        Func<string, int, IEnumerable<HistoricalMinuteBar>> readMonth
    ) {
        var rows = Prepare2023(settings, universe, readMonth);
        return BacktestEngine.RunCore(settings, options, rows, null);
    }

    public static IEnumerable<StrategyRun> Compare2023(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        HistoricalUniverse universe,
        IntradayPlan[] plans,
        Func<string, int, IEnumerable<HistoricalMinuteBar>> readMonth
    ) {
        if (plans.Length == 0 || plans.Any(p => p is null) || plans.Distinct().Count() != plans.Length)
            throw new ArgumentException("Liste de stratégies vide, incomplète ou dupliquée.");
        foreach (var plan in plans) plan.Validate();

        var rows = Prepare2023(settings, universe, readMonth, keepMinutes: true);
        yield return new StrategyRun(null, BacktestEngine.RunCore(settings, options, rows, null));
        foreach (var plan in plans)
            yield return new StrategyRun(plan, BacktestEngine.RunCore(settings, options, rows, null, plan));
    }

    internal static HistoryRow[] Prepare2023(
        OpeningRangeBreakoutSettings settings,
        HistoricalUniverse universe,
        Func<string, int, IEnumerable<HistoricalMinuteBar>> readMonth,
        bool keepMinutes = false
    ) {
        if (settings.OpeningMinutes != RangeMinutes || universe.FirstMonth < 1 ||
            universe.LastMonth > 12 || universe.FirstMonth > universe.LastMonth ||
            universe.Symbols is not { Length: > 0 } ||
            universe.Symbols.Any(s => string.IsNullOrWhiteSpace(s) || !s.All(char.IsAsciiLetterUpper)) ||
            universe.Symbols.Distinct().Count() != universe.Symbols.Length)
            throw new ArgumentException("Univers 2023, période ou plage ORB invalide.");

        var rows = new List<HistoryRow>();
        for (var month = universe.FirstMonth; month <= universe.LastMonth; month++)
        {
            foreach (var symbol in universe.Symbols)
            {
                var byDate = readMonth(symbol, month).ToLookup(b => DateOnly.FromDateTime(b.Start.UtcDateTime));
                foreach (var date in UsEquities2023.Sessions(month))
                    rows.Add(BuildRow(date, symbol, byDate[date], UsEquities2023.Schedule(date).CloseNewYork, keepMinutes));
            }
        }
        return rows.OrderBy(r => r.Date).ToArray();
    }

    private static HistoryRow BuildRow(
        DateOnly date,
        string symbol,
        IEnumerable<HistoricalMinuteBar> bars,
        TimeOnly? historicalClose = null,
        bool keepMinutes = false
    ) {
        var clock = new SessionClock(date, historicalClose ?? _close);
        var session = bars.Where(b => b.Start >= clock.OpenUtc && b.Start < clock.CloseUtc)
            .OrderBy(b => b.Start).ToArray();
        var issues = HistoricalMinuteBarValidator.Validate(symbol, clock.OpenUtc, clock.CloseUtc, session);
        if (issues.Count > 0)
            throw new InvalidDataException($"{symbol} {date:yyyy-MM-dd} : {issues.Count} anomalie(s), " +
                $"première {issues[0].Code} à {issues[0].Start:O}.");
        if (session.Any(b => b.AvailableAt != b.End))
            throw new InvalidDataException($"{symbol} {date:yyyy-MM-dd} : retard de publication non modélisé.");

        var range = session[..RangeMinutes];
        // Le premier échange est supposé observable au début de la minute, indépendamment de la barre complète.
        decimal Observed(decimal price) => historicalClose.HasValue ? price : ToCents(price);
        var samples = session.Skip(FirstSample).Select(b => Observed(b.Open)).ToArray();
        return new HistoryRow(date, symbol, Observed(range[0].Open), Observed(range.Max(b => b.High)),
            Observed(range.Min(b => b.Low)), Observed(range[^1].Close), session.Sum(b => b.Volume),
            range.Sum(b => b.Volume), samples, 0.01m)
        {
            Minutes = keepMinutes ? session : null,
            MinuteLows = historicalClose.HasValue ? session.Skip(FirstSample).Select(b => b.Low).ToArray() : null,
            Daily = new DailyPrices(session.Max(b => b.High), session.Min(b => b.Low), session[^1].Close)
        };
    }

    private static decimal ToCents(decimal price) => decimal.Round(price, 2, MidpointRounding.AwayFromZero);
}
