using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExploratoryAmbiguityTests
{
    [Fact]
    public void MissingLiquidationMinuteUsesNextObservedOpen()
    {
        var engine = new IchimokuFuturesExecution(conservativeIntrabar: true);
        engine.Submit(new IchimokuSignal(true, 100, 95, 105, 1),
            _start, _start.AddMinutes(2), _start.AddMinutes(3));
        var entry = Minute(0, 100, 101, 99, 100);
        Assert.Equal("Filled", engine.Observe(entry, entry.AvailableAtUtc, 100, 100, null)?.Kind);
        var after = Minute(5, 97, 98, 96, 97);
        var exit = engine.Observe(after, after.AvailableAtUtc, 100, 100, null);
        Assert.Equal("LateLiquidation", exit?.Reason);
        Assert.Equal(97m, exit?.Price);
    }

    private static readonly DateTimeOffset _start = DateTimeOffset.UnixEpoch;
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);

    private static Candle Minute(
        int index,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) {
        var start = _start.AddMinutes(index);
        return new(_es, start, start.AddMinutes(1), start.AddMinutes(1), open, high, low, close, 1);
    }

    private static IchimokuFuturesExecution Pending(bool isLong)
    {
        var engine = new IchimokuFuturesExecution(conservativeIntrabar: true);
        engine.Submit(new(isLong, 100, isLong ? 95 : 105, isLong ? 105 : 95, 1),
            _start, _start.AddMinutes(10), _start.AddHours(1));
        return engine;
    }

    [Theory]
    [InlineData(true, 95)]
    [InlineData(false, 105)]
    public void SameMinuteDoubleTouchClosesAtStop(bool isLong, int stop)
    {
        var engine = Pending(isLong);
        var bar = Minute(0, 100, 105, 95, 100);
        var result = engine.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Closed", result?.Kind);
        Assert.Equal("Stop", result?.Reason);
        Assert.Equal((decimal)stop, result?.Price);
        Assert.Equal(100m, engine.SameBarEntryPrice);
        Assert.Equal(1, engine.AmbiguousMinutes);
        Assert.False(engine.HasPosition);
        Assert.False(engine.HasOrder);
        var next = Minute(1, 100, 100, 100, 100);
        Assert.Null(engine.Observe(next, next.AvailableAtUtc, 100, 100, null));
        Assert.Null(engine.SameBarEntryPrice);
    }

    [Fact]
    public void OpeningBeyondLimitAndStopPreservesAdverseGap()
    {
        var engine = Pending(true);
        var bar = Minute(0, 92, 94, 90, 92);
        var result = engine.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal(100m, engine.SameBarEntryPrice);
        Assert.Equal(92m, result?.Price);
        Assert.Equal("Stop", result?.Reason);
    }

    [Fact]
    public void EarlierHighCannotGuaranteeTargetAfterLimitFill()
    {
        var engine = Pending(true);
        var first = Minute(0, 101, 105, 99, 100);
        Assert.Equal("Filled", engine.Observe(first, first.AvailableAtUtc, 101, 100, null)?.Kind);
        var second = Minute(1, 100, 106, 94, 105);
        var result = engine.Observe(second, second.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Stop", result?.Reason);
        Assert.Equal(2, engine.AmbiguousMinutes);
        Assert.Null(engine.SameBarEntryPrice);
    }

    [Fact]
    public void CloseAtTargetConfirmsCrossingAfterLimitFill()
    {
        var engine = Pending(true);
        var bar = Minute(0, 101, 106, 99, 105);
        Assert.Equal("Target", engine.Observe(bar, bar.AvailableAtUtc, 101, 100, null)?.Reason);
        Assert.Equal(100m, engine.SameBarEntryPrice);
    }

    [Fact]
    public void CloseAfterTrailingStepCanTriggerRaisedStop()
    {
        var exit = new IchimokuExit(100, 90, 110, _start.AddHours(1));
        for (var i = 0; i < 4; i++)
        {
            var bar = Minute(i, 100, 106 + 1.25m * i, 99, 105);
            Assert.Null(exit.Observe(bar, bar.AvailableAtUtc, 105, 101, null, true));
        }
        var last = Minute(4, 100, 114, 99, 101);
        Assert.Equal(IchimokuExitReason.Stop, exit.Observe(last, last.AvailableAtUtc, 105, 101, null, true));
        Assert.True(exit.UsedIntrabarAssumption);
        Assert.Equal(101.7m, exit.Stop);
    }
}
