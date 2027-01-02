using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExitVariantTests
{
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 1, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _basis = new(2000, 1, 0, 0, 20, 40, 0.05m);
    private static readonly SessionSchedule _schedule = new(5, new TimeOnly(16, 0), [360, 420, 480, 3900, 3960, 23100]);

    private static SessionReport Replay(BacktestOptions options, decimal[] prices, decimal[]? lows = null)
    {
        var before = new HistoryRow(new DateOnly(2023, 3, 1), "XYZ", 98, 99.99m, 97, 99,
            1_000_000, 1000, [100, 100, 100, 100, 100, 100], 0.01m);
        var day = before with { Date = before.Date.AddDays(1), Prices = prices, MinuteLows = lows ?? prices };
        return Assert.Single(EquityBacktestEngine.Run(_settings, options, [before, day], _schedule).Sessions);
    }

    [Fact]
    public void StopPriceUsesPriorMinuteThresholdWithSlippageBeforeNextOpen()
    {
        var options = _basis with { StopFill = "StopPrice", SlippageBps = 2 };
        var session = Replay(options, [100, 98, 98, 98, 98, 98], [99, 98, 98, 98, 98, 98]);
        var trade = Assert.Single(session.Trades);
        Assert.Equal(100.02m, trade.EntryUsd);
        Assert.Equal(99.72m, trade.StopUsd);
        Assert.Equal(99.70m, trade.ExitUsd);
        Assert.Equal(1d, trade.DurationMinutes);
        Assert.Equal("StopPrice", Assert.Single(session.Events, e => e.Kind == "Stop").Detail);
    }

    [Fact]
    public void GapCannotSellAtAnUnavailableStopPrice()
    {
        var options = _basis with { StopFill = "StopPrice" };
        var session = Replay(options, [100, 98, 98, 98, 98, 98], [100, 96, 98, 98, 98, 98]);
        Assert.Equal(98, Assert.Single(session.Trades).ExitUsd);
    }

    [Fact]
    public void TrailingStopOnlyRisesAndAppliesBeforeTheNextPrice()
    {
        var options = _basis with { ExitMode = "Trailing", StopFill = "StopPrice" };
        var session = Replay(options, [100, 101, 100.9m, 102, 102, 102], [100, 100.8m, 100.7m, 102, 102, 102]);
        Assert.Equal(100.7m, Assert.Single(session.Events, e => e.Kind == "StopRaised").PriceUsd);
        var trade = Assert.Single(session.Trades);
        Assert.Equal(99.7m, trade.StopUsd);
        Assert.Equal(100.7m, trade.ExitUsd);
        Assert.Equal(3d, trade.DurationMinutes);
    }

    [Fact]
    public void TargetAtTwiceTheInitialDistanceUsesFirstObservedOpeningPrice()
    {
        var session = Replay(_basis with { ExitMode = "Target2R" }, [100, 100.59m, 100.60m, 104, 104, 102]);
        var trade = Assert.Single(session.Trades);
        Assert.Equal("Target2R", trade.Reason);
        Assert.Equal(100.60m, trade.ExitUsd);
        Assert.Equal(2d, trade.DurationMinutes);
    }

    [Fact]
    public void ProtectiveStopPrecedesTargetObservedAtNextOpen()
    {
        var session = Replay(_basis with { ExitMode = "Target2R" },
            [100, 101, 102, 103, 104, 105], [99, 101, 102, 103, 104, 105]);
        Assert.Equal("Stop", Assert.Single(session.Trades).Reason);
    }

    [Fact]
    public void TimeExitCountsFromTheFillAndProtectiveGapHasPriority()
    {
        var options = _basis with { ExitMode = "Time60" };
        var trade = Assert.Single(Replay(options, [100, 101, 102, 103, 104, 105]).Trades);
        Assert.Equal("Time60", trade.Reason);
        Assert.Equal(60d, trade.DurationMinutes);
        Assert.Equal(104, trade.ExitUsd);
        Assert.Equal("Stop", Assert.Single(Replay(options, [100, 101, 102, 103, 97, 105]).Trades).Reason);
    }

    [Fact]
    public void UnknownModesAreRejectedEvenWithoutSignals()
    {
        Assert.Throws<ArgumentException>(() => Replay(_basis with { ExitMode = "Unknown" }, [99, 99, 99, 99, 99, 99]));
        Assert.Throws<ArgumentException>(() => Replay(_basis with { StopFill = "Unknown" }, [99, 99, 99, 99, 99, 99]));
    }
}
