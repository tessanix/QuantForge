using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuExitTests
{
    private static readonly DateTimeOffset _start = DateTimeOffset.UnixEpoch;
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);

    private static Candle Minute(
        int index,
        decimal high,
        decimal low,
        decimal close,
        decimal open = 100
    ) {
        var start = _start.AddMinutes(index);
        return new Candle(_es, start, start.AddMinutes(1), start.AddMinutes(1), open, high, low, close, 1);
    }

    [Fact]
    public void SameTickSizeDoesNotMakeAnotherContractEligible()
    {
        var exit = new IchimokuExit(100, 90, 110, _start);
        var nq = new Instrument("NQ", "CME", "USD", 0.25m);
        var bar = new Candle(nq, _start, _start.AddMinutes(1), _start.AddMinutes(1), 100, 101, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => exit.Observe(bar, bar.AvailableAtUtc, 100, 100, null));
    }

    [Theory]
    [InlineData(true, true, IchimokuExitReason.Target)]
    [InlineData(true, false, IchimokuExitReason.Stop)]
    [InlineData(false, true, IchimokuExitReason.Stop)]
    [InlineData(false, false, IchimokuExitReason.Target)]
    public void AmbiguousMinuteNeedsExtremesOrder(bool isLong, bool highFirst, IchimokuExitReason expected)
    {
        var exit = new IchimokuExit(100, isLong ? 90 : 110, isLong ? 110 : 90, _start);
        var bar = Minute(0, 110, 90, 100);
        Assert.Throws<InvalidOperationException>(() => exit.Observe(bar, bar.AvailableAtUtc, 100, 100, null));
        Assert.Equal(expected, exit.Observe(bar, bar.AvailableAtUtc, 100, 100, highFirst));
        Assert.Throws<InvalidOperationException>(() => exit.Observe(bar, bar.AvailableAtUtc, 100, 100, highFirst));
    }

    [Fact]
    public void NearStopRequiresStrictExcursionThenStrictRecovery()
    {
        var exit = new IchimokuExit(100, 90, 110, _start.AddMinutes(5));
        var first = Minute(0, 103, 92.5m, 103);
        exit.Observe(first, first.AvailableAtUtc, 100, 100, null);
        Assert.Equal(90m, exit.Stop);
        var second = Minute(1, 103, 92, 102);
        exit.Observe(second, second.AvailableAtUtc, 103, 100, null);
        Assert.Equal(90m, exit.Stop);
        var third = Minute(2, 103, 100, 103);
        exit.Observe(third, third.AvailableAtUtc, 102, 100, null);
        Assert.Equal(102m, exit.Stop);
        var gap = Minute(3, 111, 95, 105, 99);
        Assert.Equal(IchimokuExitReason.Stop, exit.Observe(gap, gap.AvailableAtUtc, 103, 100, null));
    }

    [Fact]
    public void FourExtensionsUnlockTrailingStepsOnFollowingMinute()
    {
        var exit = new IchimokuExit(100, 90, 110, _start.AddMinutes(6));
        for (var i = 0; i < 4; i++)
        {
            var bar = Minute(i, 106 + 1.25m * i, 99, 105);
            Assert.Null(exit.Observe(bar, bar.AvailableAtUtc, 105, 101, null));
            Assert.Equal(90m, exit.Stop);
        }
        Assert.Equal(117m, exit.Target);
        var next = Minute(4, 114, 99, 110);
        Assert.Throws<InvalidOperationException>(() => exit.Observe(next, next.AvailableAtUtc, 105, 101, null));
        Assert.Equal(IchimokuExitReason.Stop, exit.Observe(next, next.AvailableAtUtc, 105, 101, true));
        Assert.Equal(101.7m, exit.Stop);
    }

    [Fact]
    public void ShortExtensionAndScheduledExitWaitForAvailableBars()
    {
        var exit = new IchimokuExit(100, 110, 90, _start.AddMinutes(1));
        var first = Minute(0, 100, 94, 95);
        Assert.Throws<ArgumentException>(() => exit.Observe(first, _start, 100, 99, null));
        Assert.Null(exit.Observe(first, first.AvailableAtUtc, 100, 99, null));
        Assert.Equal(88.25m, exit.Target);
        Assert.Throws<ArgumentException>(() => exit.Observe(first, first.AvailableAtUtc, 100, 99, null));
        var last = Minute(1, 100, 94, 98);
        Assert.Equal(IchimokuExitReason.SessionEnd, exit.Observe(last, last.AvailableAtUtc, 95, 99, null));
    }
}
