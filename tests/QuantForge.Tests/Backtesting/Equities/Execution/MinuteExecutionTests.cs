using QuantForge.Core;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class MinuteExecutionTests
{
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 14, 1, 3, 0.1m, 500, 5, 10);
    private static readonly SyntheticOpeningData _stock = new("XYZ", 0.01m, 98, 99.99m, 97, 99,
        1000, 1000, 1_000_000, 3, 0);

    private static SyntheticDay Day(params SyntheticPriceEvent[] quotes) =>
        new(new DateOnly(2023, 3, 1), new TimeOnly(16, 0), 5, 14, 2000, 1, 0, 0, [_stock], quotes);

    [Fact]
    public void StopOnEntryBarBecomesVisibleOnlyAtMinuteEnd()
    {
        var report = EquitySessionReplay.Run(_settings, Day(
            new SyntheticPriceEvent(360, "XYZ", 100) { LowUsd = 99.70m },
            new SyntheticPriceEvent(420, "XYZ", 102)));
        var trade = Assert.Single(report.Trades);
        Assert.Equal(99.70m, trade.ExitUsd);
        Assert.Equal(1d, trade.DurationMinutes);
        Assert.Equal("MinuteLow", Assert.Single(report.Events, e => e.Kind == "Stop").Detail);
        Assert.Equal(-1.50m, trade.NetUsd);
    }

    [Fact]
    public void GapExitsImmediatelyBeforeAnyFurtherDecline()
    {
        var report = EquitySessionReplay.Run(_settings, Day(
            new SyntheticPriceEvent(360, "XYZ", 100) { LowUsd = 99.7001m },
            new SyntheticPriceEvent(420, "XYZ", 98) { LowUsd = 96 }));
        var trade = Assert.Single(report.Trades);
        Assert.Equal(98, trade.ExitUsd);
        Assert.Equal(1d, trade.DurationMinutes);
        Assert.Equal(-10m, trade.NetUsd);
    }

    [Fact]
    public void SlippageAppliesToBothLegsAndRiskAtStop()
    {
        var report = EquitySessionReplay.Run(_settings, Day(
            new SyntheticPriceEvent(360, "XYZ", 100) { LowUsd = 99.6m, SlippageBps = 2 }));
        var trade = Assert.Single(report.Trades);
        Assert.Equal(100.02m, trade.EntryUsd);
        Assert.Equal(99.58m, trade.ExitUsd);
        Assert.Equal(4, trade.Shares);
        Assert.Equal(-1.76m, trade.NetUsd);
        Assert.Equal(1998.24m, report.AvailableCashUsd + report.UnsettledUsd);

        var input = new SizingInput(100, 3, 1, 500, 0, 0, 0, 0.01m) { ExitSlippageBps = 2 };
        Assert.Equal(1.60m, PositionSizer.Calculate(_settings, input).RiskUsd);
        Assert.Equal("TradeRiskLimit", new RiskBook(_settings with { RiskPerTradeEur = 0.31m }, 500, 1)
            .Reserve("XYZ", input).Reason);
    }

    [Fact]
    public void NoRiskReleasedBeforeSimultaneousEntries()
    {
        var day = Day(new SyntheticPriceEvent(360, "XYZ", 100) { LowUsd = 97 },
            new SyntheticPriceEvent(360, "ABC", 100) { LowUsd = 98 }) with
        {
            Openings = [_stock, _stock with { Symbol = "ABC" }]
        };
        var settings = _settings with { RiskPerTradeEur = 1.5m, MaxOpenRiskEur = 1.5m };
        var report = EquitySessionReplay.Run(settings, day);
        Assert.Equal("XYZ", Assert.Single(report.Trades).Symbol);
        Assert.Equal("OpenRiskLimit", Assert.Single(report.Events, e => e.Kind == "Rejected").Detail);
    }

    [Fact]
    public void RejectsOverlappingBarsAndImpossiblePrices()
    {
        var quote = new SyntheticPriceEvent(360, "XYZ", 100) { LowUsd = 95 };
        Assert.Throws<ArgumentException>(() => EquitySessionReplay.Run(_settings, Day(quote, quote)));
        Assert.Throws<ArgumentException>(() => EquitySessionReplay.Run(_settings, Day(quote with { LowUsd = 101 })));
        Assert.Throws<ArgumentException>(() => EquitySessionReplay.Run(_settings, Day(quote with { SlippageBps = -1 })));
    }
}
