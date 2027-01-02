using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctDailyBiasTests
{
    private static readonly Instrument _instrument = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 4, 23, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _decision = _start.AddHours(24);

    [Theory]
    [InlineData(98.30, IctBias.Bearish)]
    [InlineData(98.29, IctBias.Bullish)]
    public void LowerWickMustExceedBothThresholdsStrictly(decimal low, IctBias expected)
    {
        var previous = Day(_start, 101, 102, low, 100);
        Assert.Equal(expected, IctDailyBias.Evaluate(previous, null, _decision));
    }

    [Theory]
    [InlineData(102.70, IctBias.Bullish)]
    [InlineData(102.71, IctBias.Bearish)]
    public void UpperWickMustExceedBothThresholdsStrictly(decimal high, IctBias expected)
    {
        var previous = Day(_start, 100, high, 99, 101);
        Assert.Equal(expected, IctDailyBias.Evaluate(previous, null, _decision));
    }

    [Fact]
    public void DoubleWickUsesDirectionOfEarlierClosedDayOnlyAboveBothStrictThresholds()
    {
        var earlier = Day(_start.AddHours(-24), 101, 102, 99, 100);
        var equal = Day(_start, 100, 102.7m, 98.2m, 101);
        var above = Day(_start, 100, 102.71m, 98.2m, 101);
        Assert.Equal(IctBias.Bullish, IctDailyBias.Evaluate(equal, earlier, _decision));
        Assert.Equal(IctBias.Bearish, IctDailyBias.Evaluate(above, earlier, _decision));
        Assert.Null(IctDailyBias.Evaluate(above, null, _decision));
    }

    [Fact]
    public void EqualOpenAndCloseCanBeNeutralOrHaveDominantWick()
    {
        var neutral = Day(_start, 100, 101, 99, 100);
        var bullish = Day(_start, 100, 101, 98, 100);
        Assert.Equal(IctBias.Neutral, IctDailyBias.Evaluate(neutral, null, _decision));
        Assert.Equal(IctBias.Bullish, IctDailyBias.Evaluate(bullish, null, _decision));
    }

    [Fact]
    public void DayMustBeReceivedAndClosedAtDecisionTime()
    {
        var previous = Day(_start, 100, 102, 99, 101, _decision.AddMinutes(2));
        Assert.Null(IctDailyBias.Evaluate(previous, null, _decision));
        Assert.Equal(IctBias.Bullish, IctDailyBias.Evaluate(previous, null, _decision.AddMinutes(2)));
    }

    [Fact]
    public void EarlierDayMustBeReceivedWhenNeededAndCannotOverlapOrBeAnotherInstrument()
    {
        var previous = Day(_start, 100, 103, 98, 101);
        var earlier = Day(_start.AddHours(-24), 101, 102, 99, 100, _decision.AddMinutes(1));
        Assert.Null(IctDailyBias.Evaluate(previous, earlier, _decision));
        Assert.Equal(IctBias.Bearish, IctDailyBias.Evaluate(previous, earlier, _decision.AddMinutes(1)));
        var overlap = Day(_start.AddHours(-23), 101, 102, 99, 100);
        Assert.Throws<ArgumentException>(() => IctDailyBias.Evaluate(previous, overlap, _decision.AddHours(1)));
        var other = new Candle(new Instrument("NQ", "XCME", "USD", 0.25m),
            _start.AddHours(-24), _start, _start, 101, 102, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => IctDailyBias.Evaluate(previous, other, _decision));
    }

    [Fact]
    public void IrrelevantFutureCandleCannotAffectBias()
    {
        var previous = Day(_start, 100, 102, 99, 101);
        var future = Day(_start.AddDays(1), 101, 102, 99, 100);
        Assert.Equal(IctBias.Bullish, IctDailyBias.Evaluate(previous, future, _decision));
    }

    private static Candle Day(
        DateTimeOffset start,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        DateTimeOffset? availableAt = null
    ) => new(_instrument, start, start.AddHours(24), availableAt ?? start.AddHours(24),
        open, high, low, close, 1);
}
