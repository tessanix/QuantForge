using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuProtectionTraceTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _signalAt.AddMinutes(-78 * 15);
    private static readonly IchimokuReplayOptions _options = new(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
    private static readonly Candle _prior = new(_es, _start.AddDays(-1), _start, _start, 100, 110, 90, 100, 1);

    private static IchimokuReplayMinute Frame(
        DateTimeOffset at,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) => new(new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1), open, high, low, close, 1),
        _prior, _signalAt.AddDays(3));

    private static IEnumerable<IchimokuReplayMinute> Warmup()
    {
        yield return Frame(_start.AddDays(-1), 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        for (var at = _start; at < _signalAt; at = at.AddMinutes(1))
            yield return Frame(at, 100, 100.25m, 99.75m, 100) with { ScheduledBreak = at == _start };
    }

    private static FuturesRollSchedule Schedule() =>
        new([new("ESH4", _start.AddDays(-1), _signalAt.AddDays(4), _start.AddDays(-1))]);

    [Fact]
    public void FlatTraceIsUniqueAndNeverRequestsFollowingInput()
    {
        var bar = Frame(_start, 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        IEnumerable<IchimokuReplayMinute> Guarded()
        {
            yield return bar;
            throw new InvalidOperationException("Une bougie future a été demandée.");
        }
        var seen = new List<IchimokuProtectionTrace>();
        var report = IchimokuReplay.Run(Guarded(), _options, traceAtUtc: bar.Bar.AvailableAtUtc, trace: seen.Add);
        var snapshot = Assert.Single(seen);
        Assert.Equal(bar.Bar.AvailableAtUtc, snapshot.AtUtc);
        Assert.Equal(bar.Bar.OpenTimeUtc, snapshot.BarStartUtc);
        Assert.False(snapshot.HasPendingOrder);
        Assert.False(snapshot.HasOpenPosition);
        Assert.Null(snapshot.Contract);
        Assert.Null(snapshot.ExpiryId);
        Assert.Equal(0, snapshot.Quantity);
        Assert.Null(snapshot.EntryPrice);
        Assert.Null(snapshot.Stop);
        Assert.Null(snapshot.Target);
        Assert.Equal(bar.Bar.CloseTimeUtc, report.EndUtc);
        Assert.Equal(bar.Bar.AvailableAtUtc, report.TraceStoppedAtUtc);
    }

    [Fact]
    public void PendingOrderAndFilledPositionHaveExactTheoreticalLevels()
    {
        var prefix = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101)).ToArray();
        var baselinePending = IchimokuReplay.Run(prefix, _options, Schedule());
        var signal = Assert.Single(baselinePending.Decisions).Signal;
        IchimokuProtectionTrace? pending = null;
        var tracedPending = IchimokuReplay.Run(prefix, _options, Schedule(),
            traceAtUtc: _signalAt.AddMinutes(1), trace: value => pending = value);
        Assert.Equal(_signalAt.AddMinutes(1), tracedPending.TraceStoppedAtUtc);
        Assert.Equal(JsonSerializer.Serialize(baselinePending), JsonSerializer.Serialize(tracedPending with { TraceStoppedAtUtc = null }));
        Assert.NotNull(pending);
        Assert.True(pending.HasPendingOrder);
        Assert.False(pending.HasOpenPosition);
        Assert.Equal(signal.Entry, pending.EntryPrice);
        Assert.Equal(signal.Stop, pending.Stop);
        Assert.Equal(signal.Target, pending.Target);
        Assert.Equal("ESH4", pending.ExpiryId);
        Assert.Equal(baselinePending.FinalReservation!.Contract, pending.Contract);
        Assert.Equal(baselinePending.FinalReservation.Quantity, pending.Quantity);

        var positionRows = prefix.Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        var baselinePosition = IchimokuReplay.Run(positionRows, _options, Schedule());
        IchimokuProtectionTrace? position = null;
        var tracedPosition = IchimokuReplay.Run(positionRows, _options, Schedule(),
            traceAtUtc: _signalAt.AddMinutes(2), trace: value => position = value);
        Assert.Equal(JsonSerializer.Serialize(baselinePosition), JsonSerializer.Serialize(tracedPosition with { TraceStoppedAtUtc = null }));
        Assert.NotNull(position);
        Assert.True(position.HasOpenPosition);
        Assert.False(position.HasPendingOrder);
        Assert.Equal(Assert.Single(baselinePosition.Events).FillPrice, position.EntryPrice);
        Assert.Equal(signal.Stop, position.Stop);
        Assert.Equal(signal.Target, position.Target);
        Assert.Equal("ESH4", position.ExpiryId);
    }

    [Fact]
    public void ProtectiveMoveIsTracedAfterTheTriggeringBar()
    {
        var prefix = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101))
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        var initial = IchimokuReplay.Run(prefix, _options, Schedule());
        var signal = Assert.Single(initial.Decisions).Signal;
        var entry = Assert.Single(initial.Events).FillPrice!.Value;
        Assert.True(signal.IsLong);
        var targetDistance = signal.Target - entry;
        var stopDistance = entry - signal.Stop;
        var close = entry + 0.25m * targetDistance;
        var low = entry - 0.8m * stopDistance;
        var trigger = Frame(_signalAt.AddMinutes(2), entry, close, low, close);
        var rows = prefix.Append(trigger).ToArray();
        var without = IchimokuReplay.Run(rows, _options, Schedule());
        IchimokuProtectionTrace? observed = null;
        var with = IchimokuReplay.Run(rows, _options, Schedule(),
            traceAtUtc: trigger.Bar.AvailableAtUtc, trace: value => observed = value);
        Assert.Equal(JsonSerializer.Serialize(without), JsonSerializer.Serialize(with with { TraceStoppedAtUtc = null }));
        Assert.NotNull(observed);
        Assert.True(observed.HasOpenPosition);
        Assert.Equal(entry + 0.2m * targetDistance, observed.Stop);
        Assert.Equal(signal.Target, observed.Target);
    }

    [Fact]
    public void TargetExtensionIsTracedAfterTheTriggeringBar()
    {
        var prefix = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101))
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        var initial = IchimokuReplay.Run(prefix, _options, Schedule());
        var signal = Assert.Single(initial.Decisions).Signal;
        var bar = Frame(_signalAt.AddMinutes(2), 100, 106, 100, 105.75m);
        var rows = prefix.Append(bar).ToArray();
        var without = IchimokuReplay.Run(rows, _options, Schedule());
        IchimokuProtectionTrace? observed = null;
        var with = IchimokuReplay.Run(rows, _options, Schedule(),
            traceAtUtc: bar.Bar.AvailableAtUtc, trace: value => observed = value);
        Assert.Equal(JsonSerializer.Serialize(without), JsonSerializer.Serialize(with with { TraceStoppedAtUtc = null }));
        Assert.NotNull(observed);
        Assert.True(observed.HasOpenPosition);
        Assert.Equal(signal.Target + 1.75m, observed.Target);
    }

    [Fact]
    public void ClosedPositionFeesAndEventsMatchWithoutTrace()
    {
        var rows = Warmup().Append(Frame(_signalAt, 100, 101, 100, 101))
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101))
            .Append(Frame(_signalAt.AddMinutes(2), 101, 110, 101, 109)).ToArray();
        var baseline = IchimokuReplay.Run(rows, _options, Schedule());
        IchimokuProtectionTrace? observed = null;
        var traced = IchimokuReplay.Run(rows, _options, Schedule(),
            traceAtUtc: _signalAt.AddMinutes(3), trace: value => observed = value);
        Assert.Equal(JsonSerializer.Serialize(baseline), JsonSerializer.Serialize(traced with { TraceStoppedAtUtc = null }));
        Assert.NotEmpty(baseline.Trades);
        Assert.Equal(2, baseline.Events.Count);
        Assert.NotNull(observed);
        Assert.False(observed.HasOpenPosition);
        Assert.False(observed.HasPendingOrder);
        Assert.Null(observed.Stop);
        Assert.Null(observed.Target);
    }

    [Fact]
    public void RequiresBothArgumentsAndAnObservedUtcInstant()
    {
        var bar = Frame(_start, 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        Assert.Throws<ArgumentException>(() => IchimokuReplay.Run([bar], _options, traceAtUtc: bar.Bar.AvailableAtUtc));
        Assert.Throws<ArgumentException>(() => IchimokuReplay.Run([bar], _options, trace: _ => { }));
        Assert.Throws<ArgumentException>(() => IchimokuReplay.Run([bar], _options,
            traceAtUtc: bar.Bar.AvailableAtUtc.ToOffset(TimeSpan.FromHours(1)), trace: _ => { }));
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run([bar], _options,
            traceAtUtc: bar.Bar.AvailableAtUtc.AddMinutes(1), trace: _ => { }));
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run([bar], _options,
            traceAtUtc: bar.Bar.AvailableAtUtc.AddMinutes(-1), trace: _ => { }));
    }

    [Fact]
    public void CallbackExceptionAbortsReplay()
    {
        var bar = Frame(_start, 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        var error = Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run([bar], _options,
            traceAtUtc: bar.Bar.AvailableAtUtc, trace: _ => throw new InvalidOperationException("trace refusée")));
        Assert.Equal("trace refusée", error.Message);
    }
}
