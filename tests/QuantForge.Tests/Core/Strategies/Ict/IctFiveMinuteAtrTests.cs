using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctFiveMinuteAtrTests
{
    private static readonly Instrument _es = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void UsesFourteenCausalTrueRangesAndRollsTheSimpleAverage()
    {
        var atr = new IctFiveMinuteAtr();
        for (var i = 0; i < 13; i++) Assert.Null(atr.Observe(Bar(i, 100, 101, 99, 100), _start.AddMinutes(5 * (i + 1))));
        Assert.Equal(37m / 14m, atr.Observe(Bar(13, 110, 111, 109, 110), _start.AddMinutes(70)));
        Assert.Equal(2m + 9m / 14m, atr.Observe(Bar(14, 110, 111, 109, 110), _start.AddMinutes(75)));
    }

    [Fact]
    public void RequiresReceivedAlignedDataAndExplicitBreakForAGap()
    {
        var atr = new IctFiveMinuteAtr();
        var first = Bar(0, 100, 101, 99, 100);
        Assert.Throws<ArgumentException>(() => atr.Observe(first, _start.AddMinutes(4)));
        Assert.Null(atr.Observe(first, _start.AddMinutes(5)));
        var next = Bar(2, 110, 111, 109, 110);
        Assert.Throws<ArgumentException>(() => atr.Observe(next, _start.AddMinutes(15)));
        Assert.Null(atr.Observe(next, _start.AddMinutes(15), scheduledBreak: true));
        Assert.Throws<ArgumentException>(() => atr.Observe(first, _start.AddMinutes(15), scheduledBreak: true));
    }

    [Fact]
    public void GapAfterVerifiedBreakUsesPreviousClose()
    {
        var atr = new IctFiveMinuteAtr();
        for (var i = 0; i < 13; i++) atr.Observe(Bar(i, 100, 101, 99, 100), _start.AddMinutes(5 * (i + 1)));
        Assert.Equal(2m + 9m / 14m,
            atr.Observe(Bar(14, 110, 111, 109, 110), _start.AddMinutes(75), scheduledBreak: true));
    }

    private static Candle Bar(int index, decimal open, decimal high, decimal low, decimal close)
    {
        var start = _start.AddMinutes(index * 5);
        return new Candle(_es, start, start.AddMinutes(5), start.AddMinutes(5), open, high, low, close, 1);
    }
}
