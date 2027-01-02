using Xunit;

namespace QuantForge.Tests;

public class EquityPerformanceTests
{
    private static SessionReport Day(int day, decimal capital, decimal net)
    {
        List<ClosedTrade> trades = net == 0
            ? []
            :
            [
                new ClosedTrade("XYZ", 1, 100, 101 + net, 80, 1, net, "Close")
                    { MfeUsd = Math.Max(0, net + 1), MaeUsd = Math.Min(0, net + 1), DurationMinutes = day }
            ];
        return new SessionReport(new DateOnly(2026, 3, day), capital, capital + net, 0, net, 0, trades, []);
    }

    [Fact]
    public void NetTradesAndClosingDrawdown()
    {
        var p = EquityPerformance.Calculate([Day(2, 100, -10), Day(3, 90, 0), Day(4, 90, 18)]);
        Assert.Equal(3, p.SessionCount);
        Assert.Equal(2, p.TradeCount);
        Assert.Equal(8m, p.NetUsd);
        Assert.Equal(10m, p.GrossUsd);
        Assert.Equal(2m, p.FeesUsd);
        Assert.Equal(0.5m, p.WinRate);
        Assert.Equal(1.8m, p.ProfitFactor);
        Assert.Equal(4m, p.ExpectancyUsd);
        Assert.Equal(10m, p.MaxDrawdownUsd);
        Assert.Equal(0.1m, p.MaxDrawdownFraction);
        Assert.Equal(9.5m, p.AverageMfeUsd);
        Assert.Equal(-4.5m, p.AverageMaeUsd);
        Assert.Equal(3d, p.AverageDurationMinutes);
        Assert.Equal(Math.Sqrt(12), p.Sharpe!.Value, 10);
        Assert.Equal(Math.Sqrt(84), p.Sortino!.Value, 10);
    }

    [Fact]
    public void EmptyAndIdlePeriodsHaveNoTradeStatistics()
    {
        foreach (var p in new[] { EquityPerformance.Calculate([]), EquityPerformance.Calculate([Day(2, 100, 0), Day(3, 100, 0)]) })
        {
            Assert.Null(p.WinRate);
            Assert.Null(p.ExpectancyUsd);
            Assert.Null(p.AverageMfeUsd);
            Assert.Null(p.ProfitFactor);
            Assert.Null(p.Sharpe);
            Assert.Null(p.Sortino);
        }
    }

    [Fact]
    public void ConstantPositiveReturnsHaveNoDenominators()
    {
        var p = EquityPerformance.Calculate([Day(2, 100, 10), Day(3, 110, 11)]);
        Assert.Null(p.ProfitFactor);
        Assert.Null(p.Sharpe);
        Assert.Null(p.Sortino);
    }

    [Fact]
    public void ConsecutiveLossesAccumulateFromPreviousHigh()
    {
        var p = EquityPerformance.Calculate([Day(2, 100, 20), Day(3, 120, -5), Day(4, 115, -7)]);
        Assert.Equal(12m, p.MaxDrawdownUsd);
        Assert.Equal(0.1m, p.MaxDrawdownFraction);
    }
}