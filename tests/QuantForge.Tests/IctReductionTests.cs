using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Strategies;
using Xunit;
using static QuantForge.Tests.PreparedIctBacktestTests;

namespace QuantForge.Tests;

public sealed class IctReductionTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void SummaryAndTradesMatchFullDecisionsAndSettlement(bool locked, bool filtered)
    {
        var block = new PreparedIctBacktest("test", Es, Minutes(), Sessions(), "ESH3", false);
        var trial = TrialFor(block, locked);
        if (filtered)
            trial = trial with { Parameters = trial.Parameters with { Entry = new(MinimumAtrPoints: 1000m) } };

        var summary = block.Run(trial, OutputRequest.For(OutputDetail.Summary), default);
        var trades = block.Run(trial, OutputRequest.For(OutputDetail.Trades, true), default);
        var full = block.Run(trial, OutputRequest.For(OutputDetail.Full, true), default);
        var trace = Assert.IsType<IctReplayResult>(full.Trace);
        Assert.True(trace.Complete);
        Assert.Null(full.Transactions);
        Assert.Null(summary.Series);
        Assert.Null(summary.Transactions);
        Assert.Null(summary.Trace);
        Assert.Null(trades.Trace);
        Assert.Equal(full with { Series = null, Trace = null }, summary);
        Assert.Equal(full.Metrics, trades.Metrics);
        Assert.Equal(full.Series!.ToArray(), trades.Series!.ToArray());
        var exits = trace.Events.Where(e => e.Kind == "Closed").ToArray();
        var fills = trace.Events.Where(e => e.Kind == "Filled").ToArray();
        var metrics = new TrialMetrics(trace.Sessions.Count, exits.Length,
            exits.Sum(e => e.NetUsd!.Value), fills.Sum(e => e.Sizing!.RoundTripFeesUsd),
            trace.MaxDrawdownUsd, DrawdownBasis.MinuteOpenAndClose,
            trace.RiskEvents.Any(e => e.Reason == "DrawdownLimit"),
            trace.Sessions.Sum(s => s.ContextCoverage.ReadySlots),
            trace.Sessions.Sum(s => s.ContextCoverage.ScheduledSlots));
        Assert.Equal(metrics, summary.Metrics);
        Assert.Equal(trace.BalanceUsd, trial.Parameters.Execution.InitialUsd + metrics.NetUsd);
        Assert.Equal(trace.Sessions.Select(s => s.EquityUsd), trades.Series!.Select(s => s.ClosingEquityUsd));
        if (filtered)
        {
            Assert.Empty(trades.Transactions!);
            Assert.Empty(fills);
            return;
        }
        var fill = Assert.Single(fills);
        var exit = Assert.Single(exits);
        var signal = trace.Decisions.Last(d => d.AtUtc < fill.AtUtc && d.Signal is not null).Signal!;
        var size = fill.Sizing!;
        var expected = new TradeMeasure(size.Contract!, size.Quantity, fill.Price!.Value, exit.Price!.Value,
            exit.NetUsd!.Value, size.RoundTripFeesUsd, Sessions()[1].TradingDate, fill.AtUtc, exit.AtUtc,
            exit.Reason, "ESH3", signal.Side == IctEntrySide.Long);
        Assert.Equal(expected, Assert.Single(trades.Transactions!));
    }

    [Fact]
    public void InterruptionAfterFillKeepsExposureWithoutInventingAClosedTrade()
    {
        var block = new PreparedIctBacktest("test", Es, Minutes(ambiguous: true), Sessions(), "ESH3", false);
        var trial = TrialFor(block);
        var full = block.Run(trial, OutputRequest.For(OutputDetail.Full, true), default);
        Assert.Equal(TrialStatus.Incomplete, full.Status);
        Assert.Equal("Filled", Assert.Single(full.Trace!.Events).Kind);
        Assert.Equal(new Exposure(0, 1, 1, null, 92.25m), full.Stop!.Remaining);
        foreach (var detail in new[] { OutputDetail.Summary, OutputDetail.Trades })
        {
            var reduced = block.Run(trial, OutputRequest.For(detail, true), default);
            Assert.Equal(full.Status, reduced.Status);
            Assert.Equal(full.Stop, reduced.Stop);
            Assert.Equal(full.Metrics, reduced.Metrics);
            Assert.Equal(Assert.Single(full.Series!), Assert.Single(reduced.Series!));
            Assert.Null(reduced.Trace);
            Assert.Equal(0, reduced.Metrics!.Trades);
            Assert.Null(reduced.Metrics.NetUsd);
            Assert.Null(reduced.Metrics.FeesUsd);
            if (detail == OutputDetail.Trades) Assert.Empty(reduced.Transactions!);
            else Assert.Null(reduced.Transactions);
        }
    }
}
