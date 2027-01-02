using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IntradayComparisonTests
{
    private static readonly IntradayPlan _plan = new("VwapMeanReversion", 0, new(10, 0), new(10, 1));
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 2, 1, 1, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _options = new(2200, 1, 0, 0, 20, 40, 0.05m);

    [Fact]
    public void FirstEligibleOpenWinsAndEachRunHasIndependentCapital()
    {
        var universe = new HistoricalUniverse(["AAA", "BBB"], 7, 7);
        var before = _plan with { EntryStart = new(9, 40), EntryEnd = new(10, 0) };
        var runs = EquityHistoricalReplay.Compare2023(_settings, _options, universe, [_plan, before], Bars).ToArray();
        Assert.Equal(EquityHistoricalReplay.Run2023(_settings, _options, universe, Bars).Metrics, runs[0].Report.Metrics);
        var firstDay = runs[1].Report.Sessions[0];
        var signal = Assert.Single(firstDay.Events, e => e.Kind == "Signal");
        Assert.Equal("BBB", signal.Symbol);
        Assert.Equal(new TimeSpan(14, 0, 0), signal.AtUtc.TimeOfDay);
        Assert.Equal(100.25m, signal.PriceUsd);
        Assert.Equal("AAA", Assert.Single(firstDay.Events, e => e.Kind == "RankExcluded").Symbol);
        Assert.Single(firstDay.Trades);
        Assert.Equal(0, runs[2].Report.Metrics.TradeCount);
        Assert.Equal(2200m, runs[2].Report.FinalUsd);
    }

    [Fact]
    public void InvalidPlansAreRejectedBeforeLoadingPrices()
    {
        Assert.Throws<ArgumentException>(() => (_plan with { Variant = 3 }).Validate());
        Assert.Throws<ArgumentException>(() => (_plan with { Strategy = "unknown" }).Validate());
        Assert.Throws<ArgumentException>(() => (_plan with { EntryStart = new(9, 30) }).Validate());
        Assert.Throws<ArgumentException>(() => (_plan with { EntryStart = new(15, 55), EntryEnd = new(16, 0) }).Validate());
        Assert.Throws<ArgumentException>(() => EquityHistoricalReplay.Compare2023(_settings, _options,
            new HistoricalUniverse(["AAA"], 7, 7), [_plan, _plan], (_, _) => throw new InvalidOperationException())
            .ToArray());
    }

    private static IEnumerable<HistoricalMinuteBar> Bars(string symbol, int month)
    {
        foreach (var date in UsEquities2023.Sessions(month))
        {
            var clock = new SessionClock(date, UsEquities2023.Schedule(date).CloseNewYork);
            for (var start = clock.OpenUtc; start < clock.CloseUtc; start = start.AddMinutes(1))
            {
                var i = (int)(start - clock.OpenUtc).TotalMinutes;
                var price = i switch { 28 => 99m, 29 => 99.9m, >= 30 => 100.25m, _ => 100m };
                var volume = symbol == "BBB" && date.Day == 6 && i < 5 ? 12000 : 6000;
                var end = start.AddMinutes(1);
                yield return new HistoricalMinuteBar(symbol, start, end, end, price, price, price, price, volume);
            }
        }
    }
}
