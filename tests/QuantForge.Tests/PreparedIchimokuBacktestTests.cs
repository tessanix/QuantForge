using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class PreparedIchimokuBacktestTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signal = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _warmup = _signal.AddMinutes(-78 * 15);
    private static readonly DateTimeOffset _start = _warmup.AddDays(-1);
    private static readonly Candle _prior = new(_es, _start, _warmup, _warmup, 100, 110, 90, 100, 1);
    private static readonly IchimokuReplayOptions _options = new(50000, 100, 4000, 400, 4, 1, 1, TimeZoneInfo.Utc,
        RiskLimits: new(1000, 2000, 0.0001m));
    private static readonly OutputRequest _full = new(true, true);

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

    private static MeasurementWindow Window(int duration) => new(_start, _start, _signal.AddMinutes(duration));

    private static Trial<IchimokuReplayOptions> TrialFor(PreparedIchimokuBacktest block, IchimokuReplayOptions? options = null) =>
        new(new(1, block.PreparationId, "evaluation", "trial"), options ?? _options, block.Window, null);

    [Theory]
    [InlineData(false, -51)]
    [InlineData(true, -56)]
    public void SameBarExitMatchesNativeReplayIncludingAmbiguityAndRisk(bool stress, int expectedNet)
    {
        var minutes = SignalMinutes().Append(Frame(_signal.AddMinutes(1), 101, 120, 90, 100)).ToArray();
        var block = new PreparedIchimokuBacktest("test", () => minutes, Window(2),
            exploratory: true, stressAmbiguity: stress);
        var options = _options with { StressAmbiguity = stress };
        var trial = TrialFor(block, options);
        var result = block.Run(trial, _full, default);
        var direct = IchimokuReplay.Run(minutes, options, exploratory: true);
        Assert.Equal(TrialStatus.Complete, result.Status);
        Assert.Equal(JsonSerializer.Serialize(direct), JsonSerializer.Serialize(result.Trace));
        var trade = Assert.Single(direct.Trades);
        Assert.Equal(trade.EntryAtUtc, trade.ExitAtUtc);
        Assert.Equal("MES", trade.Contract);
        Assert.Equal(1, trade.Quantity);
        Assert.Equal(1, result.Metrics!.AmbiguousMinutes);
        Assert.Equal((decimal)expectedNet, result.Metrics.NetUsd);
        Assert.True(result.Metrics.DrawdownTriggered);
        Assert.Null(result.Metrics.FeesUsd);
        Assert.Null(result.Metrics.MaxDrawdownUsd);
        Assert.Null(result.Metrics.DrawdownBasis);
        Assert.Equal(2, result.Metrics.Sessions);
        Assert.Equal(0, result.Series![0].Trades);
        Assert.Equal(new SessionMeasure(new DateOnly(2024, 1, 8), 50000, 50000 + expectedNet, 1), result.Series[1]);
        var withoutRisk = block.Run(TrialFor(block, options with { RiskLimits = null }), new(false, false), default);
        Assert.Null(withoutRisk.Metrics!.Sessions);
        Assert.Null(withoutRisk.Metrics.DrawdownTriggered);
        var compact = block.Run(trial, new(false, false), default);
        Assert.Equal(result with { Series = null, Trace = null }, compact);
    }

    [Fact]
    public void LastMinuteBelongsToTheWindowButIsProcessedOnlyAtReception()
    {
        var close = _start.AddMinutes(1);
        var received = close.AddSeconds(1);
        var bar = new Candle(_es, _start, close, received, 100, 101, 99, 100, 1);
        IchimokuReplayMinute[] minutes = [new(bar, null, close.AddHours(1))];
        var block = new PreparedIchimokuBacktest("test", () => minutes, new(_start, _start, close));
        var result = block.Run(TrialFor(block), _full, default);
        var direct = IchimokuReplay.Run(minutes, _options);
        Assert.Equal(TrialStatus.Complete, result.Status);
        Assert.Equal(JsonSerializer.Serialize(direct), JsonSerializer.Serialize(result.Trace));
        Assert.Equal(close, result.Trace!.EndUtc);
        Assert.Equal(received, Assert.Single(result.Trace.RiskSessions).LastAvailableAtUtc);
        var diagnostic = new PreparedIchimokuBacktest("test", () => minutes, block.Window, traceAtUtc: received);
        var prefix = diagnostic.Run(TrialFor(diagnostic), _full, default);
        Assert.Equal(TrialStatus.Incomplete, prefix.Status);
        Assert.Equal(received, prefix.Trace!.TraceStoppedAtUtc);
        Assert.Equal(close, prefix.Stop!.LastProcessedUtc);
    }

    [Fact]
    public void StrictAmbiguityDoesNotInventAPrefixOrEquity()
    {
        var block = new PreparedIchimokuBacktest("test",
            () => SignalMinutes().Append(Frame(_signal.AddMinutes(1), 101, 120, 90, 100)), Window(2));
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Failed, result.Status);
        Assert.Contains("ordre inconnu", result.Stop!.Reason);
        Assert.Equal(_signal.AddMinutes(1), result.Stop.LastProcessedUtc);
        Assert.Equal(_signal.AddMinutes(2), result.Stop.AttemptedAtUtc);
        Assert.Null(result.Stop.Remaining);
        Assert.Null(result.Trace);
        Assert.Null(result.Metrics);
        Assert.Null(result.Series);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiagnosticStopNeverRequestsNextMinuteAndKeepsReservation(bool filled)
    {
        IEnumerable<IchimokuReplayMinute> Guarded()
        {
            foreach (var minute in SignalMinutes()) yield return minute;
            if (filled) yield return Frame(_signal.AddMinutes(1), 101, 101, 100.5m, 101);
            throw new InvalidOperationException("Lecture après la trace.");
        }

        var at = _signal.AddMinutes(filled ? 2 : 1);
        var block = new PreparedIchimokuBacktest("test", Guarded, Window(3), traceAtUtc: at);
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Incomplete, result.Status);
        Assert.Equal(at, result.Trace!.TraceStoppedAtUtc);
        Assert.Equal(at, result.Stop!.LastProcessedUtc);
        Assert.Equal(new Exposure(filled ? 0 : 1, filled ? 1 : 0, 1, null, 51m), result.Stop.Remaining);
        Assert.Null(result.Metrics!.NetUsd);
        Assert.Equal(2, result.Metrics.Sessions);
        Assert.Single(result.Series!);
    }

    [Fact]
    public void PendingOrderExpiresAtExcludedBoundaryAndReleasesRisk()
    {
        var minutes = SignalMinutes().Concat(Enumerable.Range(1, 11)
            .Select(i => Frame(_signal.AddMinutes(i), 101, 101, 101, 101))).ToArray();
        var block = new PreparedIchimokuBacktest("test", () => minutes, Window(12));
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Complete, result.Status);
        var expired = Assert.Single(result.Trace!.Events);
        Assert.Equal("Expired", expired.Execution.Kind);
        Assert.Equal(_signal.AddMinutes(12), expired.Execution.AtUtc);
        Assert.Null(result.Trace.FinalReservation);
        Assert.Equal(0m, result.Metrics!.NetUsd);
        Assert.Equal(0, result.Metrics.Trades);
    }

    [Fact]
    public void ScheduleIsFrozenAndCursorIsResetAfterRejectedRoll()
    {
        var minutes = SignalMinutes()
            .Append(Frame(_signal.AddMinutes(1), 101, 101, 100.5m, 101))
            .Append(Frame(_signal.AddMinutes(2), 101, 101, 100.5m, 101)).ToArray();
        var roll = _signal.AddMinutes(2);
        FuturesContractSegment[] segments =
        [
            new("ESH4", _start, roll, _start),
            new("ESM4", roll, _signal.AddMinutes(3), roll)
        ];
        var noRisk = _options with { RiskBudgetUsd = 0 };
        var expected = IchimokuReplay.Run(minutes, noRisk, new FuturesRollSchedule(segments));
        var block = new PreparedIchimokuBacktest("test", () => minutes, Window(3), segments);
        segments[0] = segments[1];

        var trial = TrialFor(block, noRisk);
        var first = block.Run(trial, _full, default);
        Assert.Equal(TrialStatus.Complete, first.Status);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(first.Trace));
        var active = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Failed, active.Status);
        Assert.Contains("Engagement actif", active.Stop!.Reason);
        var last = block.Run(trial, _full, default);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(last.Trace));
    }

    [Fact]
    public void TruncatedFlatRunAndEmptyRunCannotBeReportedAsComplete()
    {
        var block = new PreparedIchimokuBacktest("test", () => SignalMinutes().Take(1), Window(1));
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Incomplete, result.Status);
        Assert.Null(result.Metrics!.NetUsd);
        Assert.Equal(new Exposure(0, 0, 0, null, 0m), result.Stop!.Remaining);
        var empty = new PreparedIchimokuBacktest("test", () => [], Window(1));
        Assert.Equal(TrialStatus.Failed, empty.Run(TrialFor(empty), _full, default).Status);
    }

    [Fact]
    public void RejectsUnsupportedTrialsBeforeOpeningInput()
    {
        var block = new PreparedIchimokuBacktest("test", () => throw new InvalidOperationException(), Window(1));
        var trial = TrialFor(block);
        Assert.Throws<ArgumentException>(() => block.Run(trial with { Seed = 0 }, _full, default));
        Assert.Throws<ArgumentException>(() => block.Run(trial with { Window = Window(3) }, _full, default));
        Assert.Throws<ArgumentException>(() => block.Run(TrialFor(block, _options with { StressAmbiguity = true }), _full, default));
        Assert.Throws<ArgumentException>(() => block.Run(TrialFor(block, _options with { RiskLimits = null }), _full, default));
        Assert.Throws<OperationCanceledException>(() => block.Run(trial, _full, new CancellationToken(true)));
    }
}
