using QuantForge.Backtesting;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctPositionExitTests
{
    private static readonly Instrument _instrument = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 5, 1, 14, 0, 0, TimeSpan.Zero);

    private static IctPositionExit Position(bool isLong = true, bool protect = true) => new(
        _instrument, isLong, 100, isLong ? 95 : 105,
        isLong ? 105 : 95, protect, _start, _start.AddMinutes(3));

    private static Candle Bar(int offset, decimal open, decimal high, decimal low, decimal close, int delay = 0)
    {
        var start = _start.AddMinutes(offset);
        return new Candle(_instrument, start, start.AddMinutes(1), start.AddMinutes(1 + delay),
            open, high, low, close, 10);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProtectionUsesStrictThresholdAndAppliesOnNextMinute(bool isLong)
    {
        var position = Position(isLong);
        Assert.Null(position.ObserveOpen(_start, 100));
        var threshold = isLong ? Bar(0, 100, 103.5m, 99, 101) : Bar(0, 100, 101, 96.5m, 99);
        Assert.Null(position.ObserveMinute(threshold, _start.AddMinutes(1)));
        Assert.Equal(isLong ? 95 : 105, position.Stop);
        Assert.Null(position.ObserveOpen(_start.AddMinutes(1), 100));
        var beyond = isLong ? Bar(1, 100, 103.75m, 99, 101) : Bar(1, 100, 101, 96.25m, 99);
        Assert.Null(position.ObserveMinute(beyond, _start.AddMinutes(2)));
        Assert.Equal(isLong ? 101 : 99, position.Stop);
        var exit = position.ObserveOpen(_start.AddMinutes(2), isLong ? 100.75m : 99.25m);
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal(isLong ? 100.75m : 99.25m, exit.Price);
    }

    [Theory]
    [InlineData(true, true, "Target")]
    [InlineData(true, false, "Stop")]
    [InlineData(false, true, "Stop")]
    [InlineData(false, false, "Target")]
    public void BothThresholdsRequireKnownOrder(bool isLong, bool highBeforeLow, string expected)
    {
        var position = Position(isLong);
        Assert.Null(position.ObserveOpen(_start, 100));
        var bar = Bar(0, 100, 106, 94, 100);
        Assert.Throws<InvalidOperationException>(() => position.ObserveMinute(bar, _start.AddMinutes(1)));
        var result = position.ObserveMinute(bar, _start.AddMinutes(1), highBeforeLow);
        Assert.Equal(expected, result!.Reason);
        Assert.True(position.IsClosed);
    }

    [Fact]
    public void ProtectionIsNotReplayedAgainstTheLowOfTheTriggeringMinute()
    {
        var position = Position();
        Assert.Null(position.ObserveOpen(_start, 100));
        Assert.Null(position.ObserveMinute(Bar(0, 100, 104, 99, 102), _start.AddMinutes(1)));
        Assert.Equal(101, position.Stop);
        Assert.Null(position.ObserveOpen(_start.AddMinutes(1), 102));
        var exit = position.ObserveMinute(Bar(1, 102, 102, 100.75m, 101), _start.AddMinutes(2));
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal(101, exit.Price);
    }

    [Fact]
    public void LiquidationUsesFirstObservedOpenAtScheduledTime()
    {
        var position = Position();
        for (var minute = 0; minute < 3; minute++)
        {
            Assert.Null(position.ObserveOpen(_start.AddMinutes(minute), 100));
            Assert.Null(position.ObserveMinute(Bar(minute, 100, 101, 99, 100), _start.AddMinutes(minute + 1)));
        }
        var exit = position.ObserveOpen(_start.AddMinutes(3), 100.25m);
        Assert.Equal("SessionEnd", exit!.Reason);
        Assert.Equal(100.25m, exit.Price);
    }

    [Fact]
    public void MissingOrLateMinutesCannotBeUsedForFutureDecisions()
    {
        var position = Position();
        Assert.Throws<ArgumentException>(() => position.ObserveOpen(_start.AddMinutes(1), 100));
        Assert.Null(position.ObserveOpen(_start, 100));
        var late = Bar(0, 100, 101, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => position.ObserveMinute(late, _start.AddMinutes(1)));
        Assert.Throws<ArgumentException>(() => position.ObserveMinute(late, _start.AddMinutes(2)));
        Assert.False(position.IsClosed);
        Assert.Equal(95, position.Stop);
        Assert.Null(position.ObserveMinute(Bar(0, 100, 101, 99, 100), _start.AddMinutes(1)));
        Assert.Null(position.ObserveOpen(_start.AddMinutes(1), 100));
    }

    [Theory]
    [InlineData(true, 100.5)]
    [InlineData(false, 99.5)]
    public void ProtectionRoundsToUnfavorableTick(bool isLong, decimal expectedStop)
    {
        var position = new IctPositionExit(_instrument, isLong, 100, isLong ? 96.5m : 103.5m,
            isLong ? 103.5m : 96.5m, true, _start, _start.AddMinutes(3));
        Assert.Null(position.ObserveOpen(_start, 100));
        var bar = isLong ? Bar(0, 100, 102.5m, 99, 101) : Bar(0, 100, 101, 97.5m, 99);
        Assert.Null(position.ObserveMinute(bar, _start.AddMinutes(1)));
        Assert.Equal(expectedStop, position.Stop);
    }
    [Theory]
    [InlineData(106, 99)]
    [InlineData(101, 95)]
    public void DelayedTargetOrStopCannotBeExecutedRetroactively(decimal high, decimal low)
    {
        var position = Position();
        Assert.Null(position.ObserveOpen(_start, 100));
        var bar = Bar(0, 100, high, low, 100);
        Assert.Throws<ArgumentException>(() => position.ObserveMinute(bar, _start.AddMinutes(4)));
        Assert.False(position.IsClosed);
        Assert.Equal(95, position.Stop);
    }

    [Theory]
    [InlineData(101.01, 99)]
    [InlineData(101, 98.99)]
    public void OffTickOhlcIsRejectedBeforeMutation(decimal high, decimal low)
    {
        var position = Position();
        Assert.Null(position.ObserveOpen(_start, 100));
        Assert.Throws<ArgumentException>(() =>
            position.ObserveMinute(Bar(0, 100, high, low, 100), _start.AddMinutes(1)));
        Assert.False(position.IsClosed);
        Assert.Equal(95, position.Stop);
        Assert.Null(position.ObserveMinute(Bar(0, 100, 101, 99, 100), _start.AddMinutes(1)));
    }
    [Fact]
    public void ThreeRDoesNotMoveTheStop()
    {
        var position = new IctPositionExit(_instrument, true, 100, 95, 115, false, _start, _start.AddMinutes(3));
        Assert.Null(position.ObserveOpen(_start, 100));
        Assert.Null(position.ObserveMinute(Bar(0, 100, 104, 99, 103), _start.AddMinutes(1)));
        Assert.Equal(95, position.Stop);
        Assert.Throws<ArgumentException>(() => new IctPositionExit(_instrument, true, 100, 95, 115, true,
            _start, _start.AddMinutes(3)));
    }
}
