using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class VwapMeanReversionTests
{
    private static HistoricalMinuteBar Bar(int minute, decimal close, long volume = 100)
    {
        var start = DateTimeOffset.UnixEpoch.AddMinutes(minute);
        return new HistoricalMinuteBar("ABC", start, start.AddMinutes(1), start.AddMinutes(1),
            close, close, close, close, volume);
    }

    // HLC3 vaut exactement 100 pour tester les seuils sans déplacement du VWAP.
    private static HistoricalMinuteBar AtConstantVwap(int minute, decimal close) =>
        Bar(minute, close) with { High = 300 - 2 * close };

    [Theory]
    [InlineData(0, 9950)]
    [InlineData(1, 9975)]
    [InlineData(2, 9925)]
    public void RequiresStrictRecoveryFromTheConfiguredBand(int variant, int cents)
    {
        var strategy = new VwapMeanReversion(variant);
        var threshold = cents / 100m;
        Assert.False(strategy.Observe(AtConstantVwap(0, threshold - 0.1m)));
        Assert.False(strategy.Observe(AtConstantVwap(1, threshold)));
        Assert.True(strategy.Observe(AtConstantVwap(2, threshold + 0.01m)));
        Assert.False(strategy.Observe(AtConstantVwap(3, threshold + 0.02m)));
    }

    [Fact]
    public void WeightsByVolumeAndRejectsAnAlreadyCompletedReversion()
    {
        var strategy = new VwapMeanReversion(0);
        Assert.False(strategy.Observe(Bar(0, 100, 1000)));
        Assert.False(strategy.Observe(Bar(1, 99, 1)));
        Assert.True(strategy.Observe(Bar(2, 99.6m, 1)));
        Assert.False(strategy.Observe(Bar(3, 99, 1)));
        Assert.False(strategy.Observe(Bar(4, 100, 1)));
    }

    [Fact]
    public void FallingBandAloneCannotTriggerAnEntry()
    {
        var strategy = new VwapMeanReversion(0);
        Assert.False(strategy.Observe(AtConstantVwap(0, 99.5m)));
        Assert.False(strategy.Observe(Bar(1, 99.4m)));
    }

    [Fact]
    public void EmptyMinuteBreaksTheConfirmationSequence()
    {
        var strategy = new VwapMeanReversion(0);
        Assert.False(strategy.Observe(Bar(0, 100, 0)));
        Assert.False(strategy.Observe(AtConstantVwap(1, 99)));
        Assert.False(strategy.Observe(Bar(2, 99, 0)));
        Assert.False(strategy.Observe(AtConstantVwap(3, 99.6m)));
    }

    [Fact]
    public void RejectsUnknownVariantsAndNegativeVolume()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VwapMeanReversion(3));
        var strategy = new VwapMeanReversion(0);
        Assert.Throws<ArgumentOutOfRangeException>(() => strategy.Observe(Bar(0, 100, -1)));
    }
}
