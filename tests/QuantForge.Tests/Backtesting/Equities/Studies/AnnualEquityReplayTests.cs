using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class AnnualEquityReplayTests
{
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 2, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _options = new(500, 1, 0, 0, 20, 40, 0.05m);

    [Fact]
    public void CalendarUsesExchangeHolidaysAndBothEarlyCloses()
    {
        var dates = Enumerable.Range(1, 12).SelectMany(UsEquities2023.Sessions).ToArray();
        Assert.Equal(250, dates.Length);
        Assert.DoesNotContain(new DateOnly(2023, 4, 7), dates);
        Assert.DoesNotContain(new DateOnly(2023, 6, 19), dates);
        Assert.Equal([new DateOnly(2023, 7, 3), new DateOnly(2023, 11, 24)],
            dates.Where(d => UsEquities2023.Schedule(d).CloseNewYork == new TimeOnly(13, 0)).ToArray());
        Assert.Throws<ArgumentException>(() => UsEquities2023.Schedule(new DateOnly(2023, 7, 4)));
    }

    [Fact]
    public void CashSettlesAfterTwoSettlementDaysEvenWhenMarketsOpenOnOctoberNinth()
    {
        var report = EquityHistoricalReplay.Run2023(_settings, _options, new HistoricalUniverse(["AAA"], 10, 10), Month);
        var days = report.Sessions.ToDictionary(s => s.Date.Day);
        Assert.Single(days[4].Trades);
        Assert.Equal(500m, days[5].UnsettledUsd);
        Assert.Empty(days[5].Trades);
        Assert.Single(days[6].Trades);
        Assert.Empty(days[9].Trades);
        Assert.Empty(days[10].Trades);
        Assert.Single(days[11].Trades);
        Assert.All(report.Sessions, s => Assert.Equal(500m, s.AvailableCashUsd + s.UnsettledUsd));
        Assert.DoesNotContain(report.Sessions.SelectMany(s => s.Events), e => e.Kind == "Suspended");
    }

    [Fact]
    public void SharedAccountAndShortSessionAreIndependentOfSymbolOrdering()
    {
        var universe = new HistoricalUniverse(["BBB", "AAA"], 6, 7);
        var report = EquityHistoricalReplay.Run2023(_settings, _options with { InitialUsd = 1000 }, universe, Month);
        var early = report.Sessions.Single(s => s.Date == new DateOnly(2023, 7, 3));
        Assert.Equal(17, early.Events.Last().AtUtc.UtcDateTime.Hour);
        Assert.Equal(2, report.Sessions.First().Trades.Count);
        Assert.Equal("AAA", report.Sessions.First().Trades.First().Symbol);
        Assert.Equal(1000m, report.FinalUsd);
        Assert.Throws<InvalidDataException>(() =>
            EquityHistoricalReplay.Run2023(_settings, _options, universe, (s, m) => Month(s, m).Skip(1)));
        Assert.Throws<ArgumentException>(() =>
            EquityHistoricalReplay.Run2023(_settings, _options, new HistoricalUniverse(["AAA", "AAA"], 6, 7), Month));
    }

    [Fact]
    public void DoesNotRoundObservationsBeforeTestingTheTriggerAndStop()
    {
        static IEnumerable<HistoricalMinuteBar> Fractional(string symbol, int month)
        {
            foreach (var bar in Month(symbol, month))
            {
                if (bar.Start.Day != 4) { yield return bar; continue; }
                var price = bar.Start.Minute switch
                {
                    36 => 99.009m,
                    37 => 100m,
                    38 => 99.604m,
                    _ => 100m
                };
                if (bar.Start.UtcDateTime.Hour == 13 && bar.Start.Minute is 36 or 37 or 38)
                    yield return bar with { Open = price, High = price, Low = price, Close = price };
                else yield return bar;
            }
        }

        var report = EquityHistoricalReplay.Run2023(_settings, _options, new HistoricalUniverse(["AAA"], 10, 10), Fractional);
        var first = report.Sessions.First();
        var fill = Assert.Single(first.Events, e => e.Kind == "Filled");
        Assert.Equal(37, fill.AtUtc.Minute);
        Assert.Equal(99.6m, Assert.Single(first.Trades).StopUsd);
        Assert.Equal("Liquidation", first.Trades.Single().Reason);
    }

    [Fact]
    public void SuspensionReportsTheObservedPeakAndCurrentEquity()
    {
        var options = _options with { FixedRoundTripUsd = 1, DrawdownFraction = 0.001m };
        var report = EquityHistoricalReplay.Run2023(_settings, options, new HistoricalUniverse(["AAA"], 10, 10), Month);
        var suspended = Assert.Single(report.Sessions[0].Events, e => e.Kind == "Suspended");
        Assert.Equal("DrawdownLimit", suspended.Detail);
        Assert.Equal(new RiskSnapshot(499, 500, 0.002m), suspended.Risk);
        Assert.Single(report.Sessions[0].Trades);
        Assert.Empty(report.Sessions[1].Trades);
    }

    [Fact]
    public void StudyUsesTheSameDataOnceAndIsolatesEachPortfolio()
    {
        var calls = 0;
        var options = _options with { InitialUsd = 2200, FixedRoundTripUsd = 0.70m, RoundTripBps = 4 };
        var universe = new HistoricalUniverse(["AAA"], 10, 10);
        var runs = AnnualEquityStudy.Run(_settings, options, universe, (symbol, month) =>
        {
            calls++;
            return Month(symbol, month);
        }).ToArray();
        Assert.Equal(1, calls);
        Assert.Equal(35, runs.Select(r => (r.Scenario.Options, r.Scenario.Strategy)).Distinct().Count());
        Assert.Equal(EquityHistoricalReplay.Run2023(_settings, options, universe, Month).Metrics, runs[0].Metrics);
        Assert.All(runs, run => Assert.Equal(run.Metrics.NetUsd, run.Days.Sum(d => d.NetUsd)));
        Assert.Equal(0m, runs[1].Metrics.FeesUsd);
        Assert.Throws<ArgumentException>(() => (_settings with { TriggerTicks = 0 }).Validate());
    }

    [Fact]
    public void DisabledDrawdownSwitchIsAppliedToOrbPortfolio()
    {
        var options = _options with { FixedRoundTripUsd = 1, DrawdownFraction = 0.001m };
        var universe = new HistoricalUniverse(["AAA"], 10, 10);
        var enabled = EquityHistoricalReplay.Run2023(_settings, options, universe, Month);
        var disabled = EquityHistoricalReplay.Run2023(_settings,
            options with { DrawdownLimitEnabled = false }, universe, Month);
        Assert.Contains(enabled.Sessions.SelectMany(s => s.Events), e => e.Detail == "DrawdownLimit");
        Assert.DoesNotContain(disabled.Sessions.SelectMany(s => s.Events), e => e.Detail == "DrawdownLimit");
        Assert.Empty(enabled.Sessions[1].Trades);
        Assert.NotEmpty(disabled.Sessions.Skip(1).SelectMany(s => s.Trades));
    }

    private static IEnumerable<HistoricalMinuteBar> Month(string symbol, int month)
    {
        foreach (var date in UsEquities2023.Sessions(month))
        {
            var clock = new SessionClock(date, UsEquities2023.Schedule(date).CloseNewYork);
            for (var start = clock.OpenUtc; start < clock.CloseUtc; start = start.AddMinutes(1))
            {
                var end = start.AddMinutes(1);
                yield return start < clock.OpenUtc.AddMinutes(5)
                    ? new HistoricalMinuteBar(symbol, start, end, end, 98, 99, 96, 99, 6000)
                    : new HistoricalMinuteBar(symbol, start, end, end, 100, 100, 100, 100, 6000);
            }
        }
    }
}
