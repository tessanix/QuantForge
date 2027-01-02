using QuantForge.Backtesting.Exploration;
using QuantForge.Core;
using QuantForge.Core.Indicators;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record BacktestOptions(
    decimal InitialUsd,
    decimal UsdPerEur,
    decimal FixedRoundTripUsd,
    decimal RoundTripBps,
    decimal DailyLossEur,
    decimal WeeklyLossEur,
    decimal DrawdownFraction
) {
    public decimal SlippageBps { get; init; }
    public string StopFill { get; init; } = "MinuteLow";
    public string ExitMode { get; init; } = "Close";
    public bool DrawdownLimitEnabled { get; init; } = true;
    public bool FirstSessionOfWeekOnly { get; init; }
}

public sealed record BacktestReport(
    OpeningRangeBreakoutSettings Strategy,
    BacktestOptions Options,
    int WarmupDays,
    decimal FinalUsd,
    EquityPerformance Metrics,
    List<SessionReport> Sessions);

public static class EquityBacktestEngine
{
    public static BacktestReport Run(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        IEnumerable<HistoryRow> source,
        SessionSchedule schedule
    ) {
        return RunCore(settings, options, source, schedule);
    }

    internal static BacktestReport RunCore(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        IEnumerable<HistoryRow> source,
        SessionSchedule? fixedSchedule,
        IntradayPlan? plan = null
    ) {
        return Replay(settings, options, source, fixedSchedule, plan, null)!;
    }

    internal static BacktestReport? Replay(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        IEnumerable<HistoryRow> source,
        SessionSchedule? fixedSchedule,
        IntradayPlan? plan,
        EquityReduction? reduction
    ) {
        settings.Validate();
        plan?.Validate();
        if (options.InitialUsd <= 0 || options.SlippageBps is < 0 or >= 10000)
            throw new ArgumentException("Capital ou glissement invalide.");
        if (options.StopFill is not ("MinuteLow" or "StopPrice") ||
            options.ExitMode is not ("Close" or "Time60" or "Trailing" or "Target2R" or "NearStopTarget1R"))
            throw new ArgumentException("Mode de sortie ou exécution du stop inconnu.");
        if (options.ExitMode == "NearStopTarget1R" && options.StopFill != "MinuteLow")
            throw new ArgumentException("Cette variante exige le stop MinuteLow.");
        var settlement = fixedSchedule is null ? new SettlementLedger() : null;
        if (fixedSchedule is { } fixedDay)
            ValidateSchedule(settings, fixedDay);
        var equity = options.InitialUsd;

        var guard = new LossLimitMonitor(equity, options.UsdPerEur, options.DailyLossEur,
            options.WeeklyLossEur, options.DrawdownFraction, options.DrawdownLimitEnabled);
        var history = new Dictionary<string, DailyMarketHistory>(StringComparer.Ordinal);
        List<SessionReport>? sessions = reduction is null ? [] : null;
        var rows = source.ToArray();
        if (rows.Zip(rows.Skip(1)).Any(p => p.First.Date > p.Second.Date))
            throw new ArgumentException("Les séances doivent être chronologiques.");
        HashSet<DateOnly>? weeklyEntries = null;
        if (options.FirstSessionOfWeekOnly)
        {
            if (fixedSchedule != null || plan != null)
                throw new ArgumentException("Le filtre hebdomadaire exige le calendrier 2023 et la stratégie ORB.");
            weeklyEntries = WeeklyEntryCalendar.Validate(rows.Select(r => r.Date));
        }
        var count = 0;
        foreach (var group in rows.GroupBy(r => r.Date))
        {
            var schedule = fixedSchedule ?? UsEquities2023.Schedule(group.Key);
            var day = group.OrderBy(r => r.Symbol, StringComparer.Ordinal).ToArray();

            RegisterAndValidateDay(group.Key, day, history, count == 0, settings.LookbackSessions,
                schedule.SecondsFromOpen.Count);

            if (history.Values.All(h => h.IsReady))
            {
                var openings = day.Select(r =>
                {
                    var h = history[r.Symbol];
                    return new SyntheticOpeningData(r.Symbol, r.TickUsd, r.Open, r.High, r.Low, r.Close,
                        r.OpeningVolume,
                        h.MeanOpeningVolume, h.MeanDailyVolume, h.AtrUsd, 0);
                }).ToArray();
                var entries = day.Select((row, i) => plan?.FirstEntry(row, openings[i], schedule.CloseNewYork))
                    .ToArray();
                var quotes = schedule.SecondsFromOpen.SelectMany((seconds, i) =>
                    day.Select((r, index) => new SyntheticPriceEvent(seconds, r.Symbol, r.Prices[i])
                    {
                        EntryPriority = entries[index] == seconds
                            ? r.OpeningVolume / openings[index].MeanOpeningVolume : null,
                        LowUsd = r.MinuteLows?[i],
                        SlippageBps = options.SlippageBps
                    })).ToArray();
                var pending = settlement?.BeginSession(group.Key) ?? 0;
                var scenario = new SyntheticDay(group.Key, schedule.CloseNewYork, schedule.RangeMinutes,
                    settings.LookbackSessions,
                    equity - pending, options.UsdPerEur, options.FixedRoundTripUsd, options.RoundTripBps, openings, quotes)
                {
                    Intraday = plan != null,
                    StopFill = options.StopFill,
                    ExitMode = options.ExitMode,
                    RawObservations = settlement != null,
                    PendingSettlementUsd = pending,
                    AllowEntries = weeklyEntries is null || weeklyEntries.Contains(group.Key)
                };
                guard.BeginDay(group.Key, equity);
                var result = EquitySessionReplay.Replay(settings, scenario, guard, null, null, reduction);
                settlement?.RecordSales(result.UnsettledUsd);
                var unsettled = result.UnsettledUsd + pending;
                if (result.Report is { } report)
                    sessions!.Add(report with { InitialUsd = equity, UnsettledUsd = unsettled });

                // Les ventes non réglées restent incluses dans la valeur du compte.
                var closing = result.AvailableCashUsd + unsettled;
                reduction?.EndSession(group.Key, equity, closing, result.NetUsd);
                equity = closing;
            }

            // Today's total volume, extrema and last print enter only tomorrow's indicators.
            foreach (var r in day)
            {
                var daily = r.Daily ?? new DailyPrices(Math.Max(r.High, r.Prices.Max()),
                    Math.Min(r.Low, r.Prices.Min()), r.Prices[^1]);
                history[r.Symbol].Add(r.Date, daily.High, daily.Low, daily.Close, r.Volume, r.OpeningVolume);
            }
            count++;
        }

        if (reduction is not null)
        {
            reduction.Finish(count, equity);
            return null;
        }
        if (sessions is not { Count: > 0 }) throw new ArgumentException("Historique insuffisant après amorçage.");
        return new BacktestReport(settings, options, count - sessions.Count, equity, EquityPerformance.Calculate(sessions),
            sessions);
    }

    private static void ValidateSchedule(OpeningRangeBreakoutSettings settings, SessionSchedule schedule)
    {
        if (settings.OpeningMinutes != schedule.RangeMinutes || schedule.SecondsFromOpen.Count == 0 ||
            schedule.SecondsFromOpen[0] < schedule.RangeMinutes * 60 ||
            schedule.SecondsFromOpen.Zip(schedule.SecondsFromOpen.Skip(1)).Any(p => p.First >= p.Second))
            throw new ArgumentException("Horaires incompatibles.");
    }

    private static void RegisterAndValidateDay(
        DateOnly date,
        HistoryRow[] day,
        Dictionary<string, DailyMarketHistory> history,
        bool firstDay,
        int lookback,
        int sampleCount
    ) {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            day.Select(r => r.Symbol).Distinct().Count() != day.Length)
            throw new ArgumentException($"Doublon ou week-end le {date}.");
        foreach (var r in day)
        {
            if (string.IsNullOrWhiteSpace(r.Symbol) || r.Symbol.Trim().ToUpperInvariant() != r.Symbol ||
                r.Volume < r.OpeningVolume || r.OpeningVolume <= 0 ||
                r.Low > Math.Min(r.Open, r.Close) || r.High < Math.Max(r.Open, r.Close) ||
                r.TickUsd <= 0 || r.Prices.Length != sampleCount ||
                (r.MinuteLows != null && r.MinuteLows.Length != sampleCount) ||
                r.Prices.Concat([r.Open, r.High, r.Low, r.Close])
                    .Any(p => p <= 0 || (r.MinuteLows is null && p % r.TickUsd != 0)))
                throw new ArgumentException($"Données invalides le {date} pour {r.Symbol}.");
            if (firstDay) history.Add(r.Symbol, new DailyMarketHistory(lookback));
            if (!history.ContainsKey(r.Symbol)) throw new ArgumentException("Univers synthétique variable.");
        }

        if (history.Count != day.Length) throw new ArgumentException("Symbole manquant.");
    }
}
