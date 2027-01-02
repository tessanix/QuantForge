using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class TrendPullbackTests
{
    private static HistoricalMinuteBar Minute(int index, decimal close, long volume = 100)
    {
        var start = DateTimeOffset.UnixEpoch.AddMinutes(index);
        var end = start.AddMinutes(1);
        return new HistoricalMinuteBar("ABC", start, end, end, close - 0.1m, close, close - 0.1m, close, volume);
    }

    private static TrendPullback Uptrend(int variant)
    {
        var strategy = new TrendPullback(variant);
        for (var i = 0; i < 20; i++)
            Assert.False(strategy.Observe(Minute(i, 100 + i)));
        return strategy;
    }

    [Theory]
    [InlineData(0, 100, true)]
    [InlineData(1, 100, false)]
    [InlineData(2, 100, false)]
    [InlineData(2, 101, true)]
    public void FastRecoverySeparatesTheThreeVariants(int variant, int volume, bool expected)
    {
        var strategy = Uptrend(variant);
        Assert.False(strategy.Observe(Minute(20, 114)));
        Assert.Equal(expected, strategy.Observe(Minute(21, 117, volume)));
        Assert.False(strategy.Observe(Minute(22, 118, 110)));
    }

    [Fact]
    public void SlowRecoveryCanOccurBelowTheFastAverage()
    {
        var strategy = Uptrend(1);
        Assert.False(strategy.Observe(Minute(20, 108)));
        Assert.True(strategy.Observe(Minute(21, 112)));
    }

    [Fact]
    public void RequiresABullishCloseAboveVwapAndPositiveVolume()
    {
        foreach (var recovery in new[]
                 {
                     Minute(21, 117) with { Open = 117 },
                     Minute(21, 117, 0)
                 })
        {
            var strategy = Uptrend(0);
            strategy.Observe(Minute(20, 114));
            Assert.False(strategy.Observe(recovery));
        }

        var belowVwap = new TrendPullback(0);
        for (var i = 0; i < 20; i++)
            belowVwap.Observe(Minute(i, 100 + i, i == 19 ? 1_000_000 : 100));
        belowVwap.Observe(Minute(20, 114));
        Assert.False(belowVwap.Observe(Minute(21, 117)));
    }

    [Fact]
    public void NoReboundSignalInDecliningTrend()
    {
        var strategy = new TrendPullback(0);
        for (var i = 0; i < 20; i++)
            strategy.Observe(Minute(i, 120 - i));
        Assert.False(strategy.Observe(Minute(20, 112)));
    }

    [Fact]
    public void InvalidInputCannotChangeIndicatorState()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrendPullback(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TrendPullback(3));
        var strategy = Uptrend(0);
        var bar = Minute(20, 114);
        Assert.Throws<ArgumentException>(() => strategy.Observe(bar with { AvailableAt = bar.End.AddSeconds(1) }));
        Assert.Throws<ArgumentException>(() => strategy.Observe(bar with { Symbol = "XYZ" }));
        Assert.Throws<ArgumentException>(() => strategy.Observe(Minute(21, 117)));
        Assert.False(strategy.Observe(bar));
        Assert.True(strategy.Observe(Minute(21, 117)));
    }
}
