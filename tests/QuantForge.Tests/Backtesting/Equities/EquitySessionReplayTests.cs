using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class EquitySessionReplayTests
{
    private static readonly OpeningRangeBreakoutSettings Settings = new(5, 14, 1, 3, 0.1m, 500, 5, 10);

    private static readonly SyntheticOpeningData Stock = new("XYZ", 0.01m, 98, 99.99m, 97, 99,
        1000, 1000, 1_000_000, 3, 0);

    private static SyntheticDay Day(params SyntheticPriceEvent[] quotes)
    {
        return new SyntheticDay(new DateOnly(2026, 1, 2), new TimeOnly(16, 0), 5, 14, 2000, 1.1m, 0.7m, 4,
            [Stock], quotes);
    }

    [Fact]
    public void GapThroughStopUsesObservedPriceAndDoesNotReenter()
    {
        var report = EquitySessionReplay.Run(Settings, Day(new SyntheticPriceEvent(300, "XYZ", 99.99m),
            new SyntheticPriceEvent(301, "XYZ", 100), new SyntheticPriceEvent(302, "XYZ", 99.71m),
            new SyntheticPriceEvent(303, "XYZ", 99.50m),
            new SyntheticPriceEvent(304, "XYZ", 101)));
        var trade = Assert.Single(report.Trades);
        Assert.Equal("Stop", trade.Reason);
        Assert.Equal(100m, trade.EntryUsd);
        Assert.Equal(99.70m, trade.StopUsd);
        Assert.Equal(99.50m, trade.ExitUsd);
        Assert.Equal(5, trade.Shares);
        Assert.Equal(-3.40m, report.NetUsd);
        Assert.Equal(0m, report.OpenRiskEur);
        Assert.Equal(1996.60m, report.AvailableCashUsd + report.UnsettledUsd);
    }

    [Fact]
    public void DelayedBarExcludedEvenWhenQuoteArrivesLater()
    {
        var day = Day(new SyntheticPriceEvent(310, "XYZ", 100)) with { Openings = [Stock with { DelaySeconds = 1 }] };
        var report = EquitySessionReplay.Run(Settings, day);
        Assert.Contains(report.Events, e => e.Kind == "Late");
        Assert.Empty(report.Trades);
    }

    [Fact]
    public void EntryWindowExcludesTenThirty()
    {
        var report = EquitySessionReplay.Run(Settings, Day(new SyntheticPriceEvent(3600, "XYZ", 100)));
        Assert.Contains(report.Events, e => e.Kind == "Expired");
        Assert.Empty(report.Trades);
    }

    [Fact]
    public void ShortSessionLiquidatesFiveMinutesBeforeClose()
    {
        var day = Day(new SyntheticPriceEvent(3599, "XYZ", 100), new SyntheticPriceEvent(12299, "XYZ", 101),
                new SyntheticPriceEvent(12300, "XYZ", 102))
            with
            {
                Date = new DateOnly(2026, 11, 27), CloseNewYork = new TimeOnly(13, 0)
            };
        var report = EquitySessionReplay.Run(Settings, day);
        var trade = Assert.Single(report.Trades);
        Assert.Equal("Liquidation", trade.Reason);
        Assert.Equal(102m, trade.ExitUsd);
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 17, 55, 0, TimeSpan.Zero),
            report.Events.Single(e => e.Kind == "Liquidation").AtUtc);
    }

    [Fact]
    public void MissingLiquidationQuoteFailsInsteadOfInventingFill()
    {
        var day = Day(new SyntheticPriceEvent(301, "XYZ", 100), new SyntheticPriceEvent(23099, "XYZ", 101));
        var error = Assert.Throws<ArgumentException>(() => EquitySessionReplay.Run(Settings, day));
        Assert.Contains("XYZ", error.Message);
    }

    [Theory]
    [InlineData(299)]
    [InlineData(23400)]
    public void InvalidQuoteTimeRejected(int seconds)
    {
        var day = Day(new SyntheticPriceEvent(seconds, "XYZ", 99));
        Assert.Throws<ArgumentException>(() => EquitySessionReplay.Run(Settings, day));
    }

    [Fact]
    public void RankingUsesRelativeVolumeThenSymbol()
    {
        var day = Day() with
        {
            Openings =
            [
                Stock, Stock with { Symbol = "BBB", Volume = 2000 },
                Stock with { Symbol = "AAA", Volume = 2000 }
            ]
        };
        var report = EquitySessionReplay.Run(Settings with { MaxCandidates = 1 }, day);
        Assert.Equal("AAA", report.Events.Single(e => e.Kind == "Armed").Symbol);
        Assert.Equal(2, report.Events.Count(e => e.Kind == "RankExcluded"));
    }

    [Fact]
    public void HourRangeCanEnterAfter1030()
    {
        var day = Day(new SyntheticPriceEvent(3601, "XYZ", 100), new SyntheticPriceEvent(23100, "XYZ", 101)) with
        {
            RangeMinutes = 60
        };
        var report = EquitySessionReplay.Run(Settings with { OpeningMinutes = 60 }, day);
        Assert.Equal(4.10m, Assert.Single(report.Trades).NetUsd);
    }
}