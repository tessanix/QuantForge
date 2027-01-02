using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class LeanStopComparisonTests
{
    [Fact]
    public void GapThroughStopMatchesLeanSyntheticFixture()
    {
        var settings = new OpeningRangeBreakoutSettings(5, 14, 1, 3, 0.1m, 500, 5, 10);
        var day = new SyntheticDay(
            new DateOnly(2026, 3, 10),
            new TimeOnly(16, 0),
            5,
            14,
            2200,
            1.10m,
            2,
            0,
            [new("XYZ", 0.01m, 99, 99.80m, 99, 99.80m, 50000, 25000, 2000000, 3, 0)],
            [new(360, "XYZ", 100), new(420, "XYZ", 100), new(480, "XYZ", 100),
                new(540, "XYZ", 100), new(600, "XYZ", 99.50m)]
        );
        var result = EquitySessionReplay.Run(settings, day);
        var trade = Assert.Single(result.Trades);
        Assert.Equal(5, trade.Shares);
        Assert.Equal(100m, trade.EntryUsd);
        Assert.Equal(99.70m, trade.StopUsd);
        Assert.Equal(99.50m, trade.ExitUsd);
        Assert.Equal("Stop", trade.Reason);
        Assert.Equal(-4.50m, trade.NetUsd);
        Assert.Equal(2195.50m, result.AvailableCashUsd + result.UnsettledUsd);
    }
}
