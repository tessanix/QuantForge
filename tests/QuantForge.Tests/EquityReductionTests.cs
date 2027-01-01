using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class EquityReductionTests
{
    private static HistoryRow Row(int day) =>
        new(new DateOnly(2024, 1, day), "XYZ", 98, 99.99m, 97, 99,
            1_000_000, 1000, [100, 100, 100, 100, 101], 0.01m);

    [Theory]
    [InlineData(1, true, 1)]
    [InlineData(1, false, 2)]
    [InlineData(2, true, 0)]
    public void OnlineMetricsAndTradesReconcileWithEveryNativeSession(int ticks, bool locked, int expectedTrades)
    {
        var strategy = new OpeningRangeBreakoutSettings(5, 2, 1, 3, 0.1m, 500, 5, 10) { TriggerTicks = ticks };
        var options = new BacktestOptions(500, 1, 0.5m, 2, 20, 40, 0.005m)
        {
            DrawdownLimitEnabled = locked, SlippageBps = 1
        };
        var rows = new[] { Row(8), Row(9), Row(10) with { Prices = [100, 99, 99, 99, 99] }, Row(11) };
        var engine = new PreparedEquityBacktest("test", rows, DemoCsv.Schedule, strategy.LookbackSessions);
        var trial = new Trial<EquityParameters>(new(1, "test", "evaluation", "trial"),
            new(strategy, options, null), engine.Window, null);
        var summary = engine.Run(trial, OutputRequest.For(OutputDetail.Summary), default);
        var trades = engine.Run(trial, OutputRequest.For(OutputDetail.Trades, true), default);
        var full = engine.Run(trial, OutputRequest.For(OutputDetail.Full, true), default);
        Assert.Equal(expectedTrades, full.Metrics!.Trades);
        Assert.Equal(locked && ticks == 1, full.Metrics.DrawdownTriggered);
        Assert.Equal(full.Metrics, summary.Metrics);
        Assert.Equal(full.Metrics, trades.Metrics);
        Assert.Equal(full.Series!.ToArray(), trades.Series!.ToArray());
        Assert.Equal(2, trades.Series!.Count);
        Assert.Null(full.Transactions);
        Assert.Null(summary.Trace);
        Assert.Null(summary.Transactions);
        Assert.Null(summary.Series);
        Assert.Null(trades.Trace);
        Assert.NotNull(trades.Transactions);
        Assert.Equal(expectedTrades, trades.Transactions.Count);
        var index = 0;
        foreach (var session in full.Trace!.Sessions)
        foreach (var trade in session.Trades)
        {
            var entry = Assert.Single(session.Events, e => e.Symbol == trade.Symbol && e.Kind == "Filled");
            var exit = Assert.Single(session.Events, e => e.Symbol == trade.Symbol && e.Kind == trade.Reason);
            Assert.Equal(new TradeMeasure(trade.Symbol, trade.Shares, trade.EntryUsd, trade.ExitUsd,
                trade.NetUsd, trade.FeesUsd, session.Date, entry.AtUtc, exit.AtUtc, trade.Reason, null, true),
                trades.Transactions[index++]);
        }
        Assert.Equal(index, expectedTrades);
        Assert.Equal(summary.Metrics!.NetUsd, trades.Transactions.Sum(t => t.NetUsd));
        Assert.Equal(summary.Metrics.FeesUsd, trades.Transactions.Sum(t => t.FeesUsd));
    }

    [Theory]
    [InlineData(OutputDetail.Summary)]
    [InlineData(OutputDetail.Trades)]
    [InlineData(OutputDetail.Full)]
    public void MissingLiquidationRemainsAnErrorInAllModes(OutputDetail detail)
    {
        var strategy = new OpeningRangeBreakoutSettings(5, 2, 1, 3, 0.1m, 500, 5, 10);
        var options = new BacktestOptions(500, 1, 0, 0, 20, 40, 0.05m);
        var early = DemoCsv.Schedule with { SecondsFromOpen = [360, 900, 3660, 12600, 12720] };
        var engine = new PreparedEquityBacktest("test", [Row(8), Row(9), Row(10)], early, strategy.LookbackSessions);
        var trial = new Trial<EquityParameters>(new(1, "test", "evaluation", "trial"),
            new(strategy, options, null), engine.Window, null);
        var error = Assert.Throws<ArgumentException>(() => engine.Run(trial, OutputRequest.For(detail), default));
        Assert.Contains("Liquidation impossible", error.Message);
    }
}
