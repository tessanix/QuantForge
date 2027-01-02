using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuFuturesExecutionTests
{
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

    [Fact]
    public void ExpiryPrecedesTouchAtBoundary()
    {
        var engine = new IchimokuFuturesExecution();
        engine.Submit(new(true, 100, 95, 105, 1), _start, _start.AddMinutes(1), _start.AddHours(1));
        Assert.Null(engine.Observe(Minute(0, 101, 102, 101, 101), _start.AddMinutes(1), 101, 101, null));
        Assert.Equal("Expired", engine.Observe(Minute(1, 100, 101, 99, 100), _start.AddMinutes(2), 101, 101, null)?.Kind);
    }

    [Fact]
    public void LimitAndProtectionInSameMinuteMustBeResolved()
    {
        var engine = new IchimokuFuturesExecution();
        engine.Submit(new(true, 100, 95, 105, 1), _start, _start.AddMinutes(10), _start.AddHours(1));
        var bar = Minute(0, 101, 106, 99, 100);
        Assert.Throws<InvalidOperationException>(() => engine.Observe(bar, bar.AvailableAtUtc, 101, 100, true));
        Assert.True(engine.HasOrder);
    }

    [Fact]
    public void MarketFillUsesNextOpeningAndStopGapIsAdverse()
    {
        var engine = new IchimokuFuturesExecution();
        engine.Submit(new(true, 100, 95, 105, 0), _start, _start.AddMinutes(10), _start.AddHours(1));
        var first = Minute(0, 101, 102, 100, 101);
        Assert.Equal(101m, engine.Observe(first, first.AvailableAtUtc, 100, 100, null)?.Price);
        var gap = Minute(1, 94, 95, 93, 94);
        var close = engine.Observe(gap, gap.AvailableAtUtc, 101, 100, null);
        Assert.Equal("Stop", close?.Reason);
        Assert.Equal(94m, close?.Price);
    }

    [Fact]
    public void DelayedReceptionCannotBeFollowedByAnEarlierDecision()
    {
        var engine = new IchimokuFuturesExecution();
        var delayed = new Candle(_es, _start, _start.AddMinutes(1), _start.AddMinutes(3), 100, 101, 99, 100, 1);
        engine.Observe(delayed, _start.AddMinutes(3), 100, 100, null);
        Assert.Throws<ArgumentException>(() => engine.Submit(new(true, 100, 95, 105, 0),
            _start.AddMinutes(2), _start.AddMinutes(10), _start.AddHours(1)));
        engine.Submit(new(true, 100, 95, 105, 0), _start.AddMinutes(3), _start.AddMinutes(10), _start.AddHours(1));
        var bar = Minute(3, 100, 101, 99, 100);
        Assert.Equal(_start.AddMinutes(5), engine.Observe(bar, _start.AddMinutes(5), 100, 100, null)?.AtUtc);
    }
}
