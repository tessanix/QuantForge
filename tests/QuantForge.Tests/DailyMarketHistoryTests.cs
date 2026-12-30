using QuantForge.Core.Indicators;
using QuantForge.Core;
using Xunit;

namespace QuantForge.Tests;

public sealed class DailyHistoryTests
{
    private static readonly DateOnly First = new(2026, 1, 2);

    [Fact]
    public void SeedsThenSmoothsTrueRangeAndRollsVolumes()
    {
        var h = new DailyMarketHistory(2);
        h.Add(First, 12, 10, 11, 100, 10);
        Assert.False(h.IsReady);
        Assert.Throws<InvalidOperationException>(() => h.AtrUsd);
        Assert.Throws<InvalidOperationException>(() => h.MeanOpeningVolume);
        Assert.Throws<InvalidOperationException>(() => h.MeanDailyVolume);
        h.Add(First.AddDays(3), 15, 14, 14, 200, 21);
        Assert.True(h.IsReady);
        Assert.Equal(3m, h.AtrUsd); // TR 2 puis 4 en intégrant le gap.
        Assert.Equal(15.5m, h.MeanOpeningVolume);
        h.Add(First.AddDays(4), 10, 9, 10, 301, 30);
        Assert.Equal(4m, h.AtrUsd); // TR 5, lissage de Wilder.
        Assert.Equal(250.5m, h.MeanDailyVolume);
        Assert.Equal(25.5m, h.MeanOpeningVolume);
    }

    [Fact]
    public void RejectsInvalidObservationsWithoutChangingState()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DailyMarketHistory(0));
        var h = new DailyMarketHistory(1);
        h.Add(First, 10, 10, 10, 0, 0);
        var next = First.AddDays(3);
        Assert.Throws<ArgumentException>(() => h.Add(First, 11, 10, 10, 1, 1));
        Assert.Throws<ArgumentException>(() => h.Add(First.AddDays(-1), 11, 10, 10, 1, 1));
        Assert.Throws<ArgumentException>(() => h.Add(next, 11, 10, 12, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Add(next, 11, 10, 10, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Add(next, 11, 10, 10, 1, -1));
        Assert.Equal(0m, h.AtrUsd);
        h.Add(next, 20, 19, 20, 5, 2);
        Assert.Equal(10m, h.AtrUsd);
        Assert.Equal(2m, h.MeanOpeningVolume);
    }

    [Fact]
    public void WindowSumCanExceedLongRange()
    {
        var h = new DailyMarketHistory(2);
        h.Add(First, 10, 9, 9, long.MaxValue, long.MaxValue);
        h.Add(First.AddDays(3), 10, 9, 9, long.MaxValue, long.MaxValue);
        Assert.Equal(long.MaxValue, h.MeanDailyVolume);
        Assert.Equal(long.MaxValue, h.MeanOpeningVolume);
    }
}