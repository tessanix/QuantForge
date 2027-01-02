using QuantForge.Core.Strategies;
using QuantForge.Core;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public class EquityExecutionBoundaryTests
{
    [Fact]
    public void LiquidationAt1555CannotUseThe1556Price()
    {
        // LEAN timestamps each minute at its end. The first 102 USD print arrives at 15:56.
        var quotes = Enumerable.Range(5, 385)
            .Select(i => new SyntheticPriceEvent((i + 1) * 60, "XYZ", i < 385 ? 100m : 102m))
            .Where(q => q.SecondsFromOpen < 390 * 60).ToArray();
        var scenario = new SyntheticDay(new DateOnly(2026, 3, 10), new TimeOnly(16, 0), 5, 14,
            2200, 1.10m, 2, 0,
            [new SyntheticOpeningData("XYZ", 0.01m, 99, 99.8m, 99, 99.8m, 50000, 25000, 2000000, 3, 0)], quotes);
        var report = EquitySessionReplay.Run(new OpeningRangeBreakoutSettings(5, 14, 1, 3, 0.1m, 500, 5, 10), scenario);
        var trade = Assert.Single(report.Trades);
        Assert.Equal(5, trade.Shares);
        Assert.Equal(100m, trade.EntryUsd);
        Assert.Equal(100m, trade.ExitUsd);
        Assert.Equal(2m, trade.FeesUsd);
        Assert.Equal(2198m, report.AvailableCashUsd + report.UnsettledUsd);
    }

    [Fact]
    public void ReplayAcceptsAlternateScheduleAndTickWithoutCsv()
    {
        var schedule = new SessionSchedule(15, new TimeOnly(13, 0), [960, 12300]);

        HistoryRow Row(int day)
        {
            return new HistoryRow(new DateOnly(2026, 1, day), "XYZ", 98, 99.95m, 97, 99,
                2000000, 10000, [100, 101], 0.05m);
        }

        var report = EquityBacktestEngine.Run(new OpeningRangeBreakoutSettings(15, 2, 1, 3, 0.1m, 500, 5, 10),
            new BacktestOptions(2200, 1.1m, 2, 0, 20, 40, 0.05m), [Row(7), Row(8), Row(9)], schedule);
        var session = Assert.Single(report.Sessions);
        Assert.Equal(100m, Assert.Single(session.Events, e => e.Kind == "Armed").PriceUsd);
        Assert.Equal(3m, session.NetUsd);
    }
}