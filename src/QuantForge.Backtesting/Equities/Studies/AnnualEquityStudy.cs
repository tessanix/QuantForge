using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record StudyScenario(
    string Group,
    string Name,
    OpeningRangeBreakoutSettings Strategy,
    BacktestOptions Options);

public sealed record StudyDay(DateOnly Date, decimal NetUsd, int Trades);
public sealed record StudyResult(
    StudyScenario Scenario,
    EquityPerformance Metrics,
    DateOnly? DrawdownLock,
    Dictionary<string, int> Exits,
    StudyDay[] Days);

public static class AnnualEquityStudy
{
    public static IEnumerable<StudyResult> Run(
        OpeningRangeBreakoutSettings strategy,
        BacktestOptions options,
        HistoricalUniverse universe,
        Func<string, int, IEnumerable<HistoricalMinuteBar>> readMonth
    ) {
        var rows = EquityHistoricalReplay.Prepare2023(strategy, universe, readMonth);
        foreach (var scenario in Scenarios(strategy, options))
        {
            var report = EquityBacktestEngine.RunCore(scenario.Strategy, scenario.Options, rows, null);
            var locked = report.Sessions.FirstOrDefault(s =>
                s.Events.Any(e => e.Kind == "Suspended" && e.Detail == "DrawdownLimit"));
            var exits = report.Sessions.SelectMany(s => s.Trades).GroupBy(t => t.Reason)
                .ToDictionary(g => g.Key, g => g.Count());
            var days = report.Sessions.Select(s => new StudyDay(s.Date, s.NetUsd, s.Trades.Count)).ToArray();
            yield return new StudyResult(scenario, report.Metrics, locked?.Date, exits, days);
        }
    }

    private static IEnumerable<StudyScenario> Scenarios(OpeningRangeBreakoutSettings strategy, BacktestOptions options)
    {
        if (options is not { ExitMode: "Close", StopFill: "MinuteLow", SlippageBps: 0,
            FixedRoundTripUsd: 0.70m, RoundTripBps: 4, InitialUsd: 2200 } ||
            strategy is not { TriggerTicks: 1, MinimumRelativeVolume: 1, StopAtrFraction: 0.10m })
            throw new ArgumentException("Utiliser les paramètres de référence de la vague 8.");

        yield return new("Référence", "ORB V1", strategy, options);
        yield return new("Coûts", "Sans frais", strategy, options with { FixedRoundTripUsd = 0, RoundTripBps = 0 });
        yield return new("Coûts", "4 pb seuls", strategy, options with { FixedRoundTripUsd = 0 });
        yield return new("Coûts", "0,70 $ seuls", strategy, options with { RoundTripBps = 0 });
        yield return new("Coûts", "2 $ seuls", strategy, options with { FixedRoundTripUsd = 2, RoundTripBps = 0 });
        yield return new("Coûts", "2 $ + 4 pb", strategy, options with { FixedRoundTripUsd = 2 });
        yield return new("Coûts", "Glissement 1 pb", strategy, options with { SlippageBps = 1 });
        yield return new("Coûts", "Glissement 2 pb", strategy, options with { SlippageBps = 2 });
        foreach (var capital in new[] { 1100, 4400 })
            yield return new("Capital", $"{capital} USD", strategy, options with { InitialUsd = capital });

        foreach (var fill in new[] { "MinuteLow", "StopPrice" })
        foreach (var slip in new[] { 0, 1 })
        {
            var execution = options with { StopFill = fill, SlippageBps = slip };
            if (fill == "StopPrice")
                yield return new("Sorties", "Clôture", strategy, execution);
            foreach (var mode in new[] { "Time60", "Trailing", "Target2R" })
                yield return new("Sorties", mode, strategy, execution with { ExitMode = mode });
            yield return new("Sorties", "ATR 15 %", strategy with { StopAtrFraction = 0.15m }, execution);
            yield return new("Sorties", "ATR 20 %", strategy with { StopAtrFraction = 0.20m }, execution);
        }

        yield return new("Entrées", "RVOL 1,25", strategy with { MinimumRelativeVolume = 1.25m }, options);
        yield return new("Entrées", "RVOL 1,50", strategy with { MinimumRelativeVolume = 1.5m }, options);
        yield return new("Entrées", "Seuil 3 pas", strategy with { TriggerTicks = 3 }, options);
    }
}
