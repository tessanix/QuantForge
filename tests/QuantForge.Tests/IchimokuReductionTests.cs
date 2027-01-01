using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuReductionTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signal = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _warmup = _signal.AddMinutes(-78 * 15);
    private static readonly DateTimeOffset _start = _warmup.AddDays(-1);
    private static readonly Candle _prior = new(_es, _start, _warmup, _warmup, 100, 110, 90, 100, 1);
    private static readonly IchimokuReplayOptions _options = new(50000, 100, 4000, 400, 4, 1, 1, TimeZoneInfo.Utc,
        RiskLimits: new(1000, 2000, 0.0001m));

    private static IchimokuReplayMinute Frame(
        DateTimeOffset at,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) => new(new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1), open, high, low, close, 1),
        _prior, _signal.AddHours(1));

    private static IEnumerable<IchimokuReplayMinute> SignalMinutes()
    {
        yield return Frame(_start, 100, 100.25m, 99.75m, 100) with
        {
            PriorSession = null, LiquidationBarStartUtc = _start.AddMinutes(1)
        };
        for (var at = _warmup; at < _signal; at = at.AddMinutes(1))
            yield return Frame(at, 100, 100.25m, 99.75m, 100) with { ScheduledBreak = at == _warmup };
        yield return Frame(_signal, 100, 101, 100, 101);
    }

    private static Trial<IchimokuReplayOptions> TrialFor(PreparedIchimokuBacktest block, IchimokuReplayOptions options) =>
        new(new(1, block.PreparationId, "evaluation", "trial"), options, block.Window, null);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void LevelsMatchNativeSameBarExitAndSessionEnd(bool stress, bool monitored)
    {
        var minutes = SignalMinutes().Append(Frame(_signal.AddMinutes(1), 101, 120, 90, 100)).ToArray();
        var end = minutes[^1].Bar.CloseTimeUtc;
        FuturesContractSegment[] segments = [new("ESH4", _start, end, _start)];
        var block = new PreparedIchimokuBacktest("test", () => minutes, new(_start, _start, end),
            segments, exploratory: true, stressAmbiguity: stress);
        var options = _options with { StressAmbiguity = stress, RiskLimits = monitored ? _options.RiskLimits : null };
        var direct = IchimokuReplay.Run(minutes, options, new FuturesRollSchedule(segments), exploratory: true);
        var trial = TrialFor(block, options);
        var full = block.Run(trial, OutputRequest.For(OutputDetail.Full, monitored), default);
        var summary = block.Run(trial, OutputRequest.For(OutputDetail.Summary, monitored), default);
        var trades = block.Run(trial, OutputRequest.For(OutputDetail.Trades, monitored), default);

        Assert.Equal(TrialStatus.Complete, summary.Status);
        Assert.Equal(JsonSerializer.Serialize(direct), JsonSerializer.Serialize(full.Trace));
        Assert.Null(full.Transactions);
        Assert.Null(summary.Trace);
        Assert.Null(summary.Transactions);
        Assert.Null(trades.Trace);
        Assert.Equal(full.Metrics, summary.Metrics);
        Assert.Equal(full.Metrics, trades.Metrics);
        Assert.Equal(full.Series, summary.Series);
        Assert.Equal(full.Series, trades.Series);
        Assert.Equal(direct.Trades.Sum(t => t.NetUsd), summary.Metrics!.NetUsd);
        Assert.Equal(direct.Trades.Count, summary.Metrics.Trades);
        Assert.Equal(direct.AmbiguousMinutes, summary.Metrics.AmbiguousMinutes);
        Assert.Null(summary.Metrics.FeesUsd);
        Assert.Null(summary.Metrics.MaxDrawdownUsd);
        if (monitored)
        {
            Assert.Equal(direct.RiskEvents.Any(e => e.Reason == "DrawdownLimit"), summary.Metrics.DrawdownTriggered);
            Assert.Equal(direct.RiskSessions.Count, summary.Metrics.Sessions);
            Assert.Equal(direct.RiskSessions.Select(s => s.EquityUsd), summary.Series!.Select(s => s.ClosingEquityUsd));
            Assert.Equal(new[] { 0, 1 }, summary.Series!.Select(s => s.Trades));
        }
        else
        {
            Assert.Null(summary.Metrics.DrawdownTriggered);
            Assert.Null(summary.Metrics.Sessions);
            Assert.Null(summary.Series);
        }
        var trade = Assert.Single(direct.Trades);
        var closed = Assert.Single(direct.Events, e => e.Execution.Kind == "Closed");
        var decision = direct.Decisions.First(d => d.Size.Quantity > 0);
        var expected = new TradeMeasure(trade.Contract, trade.Quantity, trade.EntryPrice, trade.ExitPrice,
            trade.NetUsd, decision.Size.RoundTripFeesUsd, new DateOnly(2024, 1, 8), trade.EntryAtUtc, trade.ExitAtUtc,
            closed.Execution.Reason, trade.ExpiryId, decision.Signal.IsLong);
        Assert.Equal(expected, Assert.Single(trades.Transactions!));
        var diagnostic = block.Run(trial, new(monitored, true) { IncludeTrades = true }, default);
        Assert.Equal(expected, Assert.Single(diagnostic.Transactions!));
        Assert.Equal(JsonSerializer.Serialize(direct), JsonSerializer.Serialize(diagnostic.Trace));
    }

    [Fact]
    public void DiagnosticStopAfterFillNeverPublishesAnOpenTradeAsClosed()
    {
        IEnumerable<IchimokuReplayMinute> UntilFill()
        {
            foreach (var minute in SignalMinutes()) yield return minute;
            yield return Frame(_signal.AddMinutes(1), 101, 101, 100.5m, 101);
            throw new InvalidOperationException("Lecture après la trace.");
        }

        var at = _signal.AddMinutes(2);
        var block = new PreparedIchimokuBacktest("test", UntilFill, new(_start, _start, at.AddMinutes(2)), traceAtUtc: at);
        var trial = TrialFor(block, _options);
        var full = block.Run(trial, OutputRequest.For(OutputDetail.Full, true), default);
        var summary = block.Run(trial, OutputRequest.For(OutputDetail.Summary, true), default);
        var trades = block.Run(trial, OutputRequest.For(OutputDetail.Trades, true), default);
        Assert.Equal(TrialStatus.Incomplete, full.Status);
        Assert.True(full.Trace!.HasOpenPosition);
        Assert.Equal(1, full.Stop!.Remaining!.Reservations);
        Assert.Equal(full.Stop, summary.Stop);
        Assert.Equal(full.Stop, trades.Stop);
        Assert.Null(summary.Metrics!.NetUsd);
        Assert.Equal(full.Metrics, summary.Metrics);
        Assert.Equal(full.Metrics, trades.Metrics);
        Assert.Single(trades.Series!);
        Assert.Equal(full.Series, summary.Series);
        Assert.Equal(full.Series, trades.Series);
        Assert.Null(trades.Trace);
        Assert.Empty(trades.Transactions!);
    }
}
