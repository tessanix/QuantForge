using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class NearStopTargetTests
{
    private static SessionReport Run(decimal[] prices, decimal[]? lows, decimal fee = 0, decimal priorLow = 97, decimal drawdown = 0.05m)
    {
        var settings = new OpeningRangeBreakoutSettings(5, 1, 1, 3, 0.1m, 500, 5, 10);
        var options = new BacktestOptions(2000, 1, fee, 0, 20, 40, drawdown) { ExitMode = "NearStopTarget1R" };
        var schedule = new SessionSchedule(5, new TimeOnly(16, 0), Enumerable.Range(6, 384).Select(m => m * 60).ToArray());
        var before = new HistoryRow(new DateOnly(2023, 3, 1), "XYZ", 98, 99.99m, priorLow, 99,
            1_000_000, 1000, [100, 100, 100, 100, 100, 100], 0.01m);
        var fullPrices = prices.Length == 384 ? prices : prices.Take(5).Concat(Enumerable.Repeat(prices[5], 379)).ToArray();
        var fullLows = lows is null ? null : lows.Length == 384 ? lows : lows.Take(5).Concat(Enumerable.Repeat(lows[5], 379)).ToArray();
        before = before with { Prices = Enumerable.Repeat(100m, 384).ToArray() };
        var day = before with { Date = before.Date.AddDays(1), Prices = fullPrices, MinuteLows = fullLows };
        return Assert.Single(EquityBacktestEngine.Run(settings, options, [before, day], schedule).Sessions);
    }

    [Fact]
    public void FractionalProtectionRoundsDownToTick()
    {
        var day = Run([100, 100.07m, 100.10m, 100.10m, 100.10m, 100.10m],
            [99.76m, 100.07m, 100.10m, 100.10m, 100.10m, 100.10m], priorLow: 96.9m);
        Assert.Equal(100.06m, Assert.Single(day.Events, e => e.Kind == "StopRaised").PriceUsd);
    }

    [Fact]
    public void ProtectionAndStopRemainActiveAfterSuspension()
    {
        var day = Run([100, 100.06m, 100.05m, 100.05m, 100.05m, 100.05m],
            [99.77m, 100.06m, 100.05m, 100.05m, 100.05m, 100.05m], fee: 1, drawdown: 0.0001m);
        var suspended = day.Events.FindIndex(e => e.Kind == "Suspended");
        Assert.True(suspended >= 0 && suspended < day.Events.FindIndex(e => e.Kind == "StopRaised"));
        Assert.Equal("Stop", Assert.Single(day.Trades).Reason);
    }

    [Fact]
    public void MissingMinuteLowsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Run([100, 100, 100, 100, 100, 100], null));
    }

    [Fact]
    public void MissingObservationMinuteIsRejected()
    {
        var settings = new OpeningRangeBreakoutSettings(5, 1, 1, 3, 0.1m, 500, 5, 10);
        var options = new BacktestOptions(2000, 1, 0, 0, 20, 40, 0.05m) { ExitMode = "NearStopTarget1R" };
        var schedule = new SessionSchedule(5, new TimeOnly(16, 0), [360, 480]);
        var row = new HistoryRow(new DateOnly(2023, 3, 1), "XYZ", 98, 99.99m, 97, 99,
            1_000_000, 1000, [100, 100], 0.01m) { MinuteLows = [100, 100] };
        Assert.Throws<ArgumentException>(() => EquityBacktestEngine.Run(settings, options,
            [row, row with { Date = row.Date.AddDays(1) }], schedule));
    }

    [Fact]
    public void CompletedNearStopRaisesOnlyOnLaterObservation()
    {
        var day = Run([100, 100.06m, 100.05m, 100.06m, 100.10m, 100.10m],
            [99.77m, 100.06m, 100.05m, 100.06m, 100.10m, 100.10m]);
        Assert.Equal(100.06m, Assert.Single(day.Events, e => e.Kind == "StopRaised").PriceUsd);
        Assert.Equal("Stop", Assert.Single(day.Trades).Reason);
        Assert.Equal(100.06m, day.Trades.Single().ExitUsd);
    }

    [Fact]
    public void ExactNearStopThresholdDoesNotRaiseAndTargetUsesObservedPrice()
    {
        var day = Run([100, 100.06m, 100.30m, 101, 101, 101],
            [99.775m, 100.06m, 100.30m, 101, 101, 101], 1);
        Assert.DoesNotContain(day.Events, e => e.Kind == "StopRaised");
        var trade = Assert.Single(day.Trades);
        Assert.Equal("Target1R", trade.Reason);
        Assert.Equal(100.30m, trade.ExitUsd);
        Assert.Equal(1, trade.FeesUsd);
    }

    [Fact]
    public void StopInCompletedMinutePrecedesTargetAndGapUsesObservedPrice()
    {
        var stopped = Run([100, 100.30m, 101, 101, 101, 101], [99.70m, 100.30m, 101, 101, 101, 101]);
        Assert.Equal("Stop", Assert.Single(stopped.Trades).Reason);
        var gap = Run([100, 98, 98, 98, 98, 98], [100, 98, 98, 98, 98, 98]);
        Assert.Equal(98, Assert.Single(gap.Trades).ExitUsd);
    }

    [Fact]
    public void MandatoryLiquidationPrecedesTargetAtClosingBoundary()
    {
        var prices = Enumerable.Range(6, 384).Select(m => m >= 385 ? 101m : 100m).ToArray();
        var day = Run(prices, prices);
        Assert.Equal("Liquidation", Assert.Single(day.Trades).Reason);
        Assert.Equal(101m, day.Trades.Single().ExitUsd);
        Assert.Equal(0m, day.OpenRiskEur);
    }
}
