using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctReplayEngineTests
{
    private static readonly Instrument _es = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _liquidation = new(2023, 1, 3, 21, 45, 0, TimeSpan.Zero);
    private static readonly DateOnly _date = new(2023, 1, 3);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplaysSignalAtLaterOpenAndMaintainsStopUnderRiskLock(bool drawdownEnabled)
    {
        var engine = Engine(drawdownEnabled);
        var bars = WarmupBars();
        foreach (var bar in bars.Take(bars.Count - 1)) engine.Observe(new(bar, _date, _liquidation));
        var last = bars[^1];
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(last, _date, _liquidation, Context(m5, bars)));
        Assert.True(engine.Snapshot().HasPendingOrder);

        var sharedBoundary = Minute(m5.CloseTimeUtc, 130, 130, 130, 130);
        engine.Observe(new(sharedBoundary, _date, _liquidation));
        Assert.True(engine.Snapshot().HasPendingOrder);
        Assert.Empty(engine.Snapshot().Events);

        var later = Minute(sharedBoundary.CloseTimeUtc, 130, 130.25m, 129.75m, 130);
        engine.Observe(new(later, _date, _liquidation));
        var entry = Assert.Single(engine.Snapshot().Events, e => e.Kind == "Filled");
        Assert.Equal(m5.CloseTimeUtc.AddMinutes(1), entry.AtUtc);
        Assert.Equal("MES", entry.Sizing!.Contract);
        Assert.Equal(drawdownEnabled, engine.Snapshot().RiskEvents.Any(e => e.Reason == "DrawdownLimit"));

        var stop = Minute(later.CloseTimeUtc, 130, 130, 98, 99);
        engine.Observe(new(stop, _date, _liquidation));
        Assert.Equal("Stop", Assert.Single(engine.Snapshot().Events, e => e.Kind == "Closed").Reason);
        var result = engine.Finish(stop.CloseTimeUtc);
        Assert.True(result.Complete);
        Assert.False(result.HasOpenPosition);
        Assert.Equal(0, result.ReservedRiskUsd);
        Assert.Single(result.Sessions);
    }

    [Fact]
    public void DirectContextCoveringMissingPricesCannotTriggerAnEntryAfterWarmup()
    {
        var engine = Engine(allowMissingMinutes: true);
        engine.Observe(new(Minute(_start.AddMinutes(-3), 100, 100, 100, 100), _date, _liquidation));
        var bars = WarmupBars();
        foreach (var bar in bars.SkipLast(1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        var result = engine.Snapshot();
        Assert.False(result.HasPendingOrder);
        Assert.Equal("ContextUnavailable", Assert.Single(result.Decisions).Refusal);
    }

    [Fact]
    public void GapCancelsPendingEntryBeforeTheNextPrice()
    {
        var engine = Engine(allowMissingMinutes: true);
        var bars = WarmupBars();
        foreach (var bar in bars.SkipLast(1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        var resume = m5.CloseTimeUtc.AddMinutes(2);
        engine.Observe(new(Minute(resume, 130, 130, 130, 130), _date, _liquidation));
        var result = engine.Snapshot();
        Assert.False(result.HasPendingOrder);
        Assert.False(result.HasOpenPosition);
        Assert.Equal("Cancelled", Assert.Single(result.Events).Kind);
        var gap = Assert.Single(result.MissingMinuteGaps!);
        Assert.True(gap.EntryPending);
        Assert.Equal(m5.CloseTimeUtc, gap.StartUtc);
        Assert.Equal(resume, gap.ResumedAtUtc);
        Assert.Null(gap.ContextReadyAtUtc);
    }

    [Fact]
    public void GapKeepsProtectionUnderDrawdownLockAndUsesFirstObservedPrice()
    {
        var engine = Engine(allowMissingMinutes: true);
        var bars = WarmupBars();
        foreach (var bar in bars.SkipLast(1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        for (var i = 0; i < 2; i++)
            engine.Observe(new(Minute(m5.CloseTimeUtc.AddMinutes(i), 130, 130, 130, 130), _date, _liquidation));
        Assert.Contains(engine.Snapshot().RiskEvents, e => e.Reason == "DrawdownLimit");
        var resume = m5.CloseTimeUtc.AddMinutes(8);
        engine.Observe(new(Minute(resume, 95, 95, 94, 95), _date, _liquidation));
        var result = engine.Snapshot();
        var gap = Assert.Single(result.MissingMinuteGaps!);
        Assert.True(gap.PositionOpen);
        Assert.True(gap.ActiveStop > 95);
        var exit = Assert.Single(result.Events, e => e.Kind == "Closed");
        Assert.Equal("Stop", exit.Reason);
        Assert.Equal(resume, exit.AtUtc);
        Assert.Equal(94.75m, exit.Price);
        Assert.Equal(0m, result.ReservedRiskUsd);
    }

    [Fact]
    public void RejectsGapAndPreservesIncompleteStatus()
    {
        var engine = Engine();
        engine.Observe(new(Minute(_start, 100, 101, 99, 100), _date, _liquidation));
        Assert.Throws<InvalidOperationException>(() =>
            engine.Observe(new(Minute(_start.AddMinutes(2), 100, 101, 99, 100), _date, _liquidation)));
        Assert.False(engine.Snapshot().Complete);
        Assert.Throws<InvalidOperationException>(() => engine.Finish(_start.AddMinutes(3)));
    }

    [Fact]
    public void ContextCannotSubstituteDifferentFiveMinutePrices()
    {
        var engine = Engine();
        var bars = WarmupBars();
        foreach (var bar in bars.Take(bars.Count - 1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        var context = Context(m5, bars);
        var other = new Candle(_es, m5.OpenTimeUtc, m5.CloseTimeUtc, m5.AvailableAtUtc,
            m5.Open, m5.High + 0.25m, m5.Low, m5.Close, m5.Volume);
        Assert.Throws<ArgumentException>(() => engine.Observe(new(bars[^1], _date, _liquidation,
            context with { CurrentM5 = other })));
        Assert.False(engine.Snapshot().Complete);
    }

    [Fact]
    public void RefusesFutureOrOffTickMinuteBeforeProcessing()
    {
        var engine = Engine();
        var future = new Candle(_es, _start, _start.AddMinutes(1), _start.AddMinutes(2), 100, 101, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => engine.Observe(new(future, _date, _liquidation)));
        Assert.Empty(engine.Snapshot().Events);
    }

    [Fact]
    public void AmbiguousMinuteStopsReplayWithoutErasingThePositionOrReservation()
    {
        var engine = Engine(false);
        var bars = WarmupBars();
        foreach (var bar in bars.Take(bars.Count - 1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        engine.Observe(new(Minute(m5.CloseTimeUtc, 130, 130, 130, 130), _date, _liquidation));
        var firstOpen = m5.CloseTimeUtc.AddMinutes(1);
        var ambiguous = Minute(firstOpen, 130, 226, 98, 130);
        Assert.Throws<InvalidOperationException>(() => engine.Observe(new(ambiguous, _date, _liquidation)));
        var snapshot = engine.Snapshot();
        Assert.False(snapshot.Complete);
        Assert.True(snapshot.HasOpenPosition);
        Assert.True(snapshot.ReservedRiskUsd > 0);
        Assert.Throws<InvalidOperationException>(() => engine.Finish(ambiguous.CloseTimeUtc));
    }

    [Theory]
    [InlineData("ESH3", "ESM3", 0)]
    [InlineData(null, null, 1)]
    public void RejectsExpiryOrLiquidationChangeWithinSession(
        string? firstExpiry, string? nextExpiry, int liquidationShiftMinutes)
    {
        var engine = Engine();
        engine.Observe(new(Minute(_start, 100, 101, 99, 100), _date, _liquidation, ExpiryId: firstExpiry));
        var next = new IctReplayFrame(Minute(_start.AddMinutes(1), 100, 101, 99, 100),
            _date, _liquidation.AddMinutes(liquidationShiftMinutes), ExpiryId: nextExpiry);
        Assert.Throws<ArgumentException>(() => engine.Observe(next));
        Assert.False(engine.Snapshot().Complete);
    }

    [Fact]
    public void InvalidFutureExtremeCannotPreventAnEntryAlreadyMadeAtTheOpen()
    {
        var engine = Engine(false);
        var bars = WarmupBars();
        foreach (var bar in bars.Take(bars.Count - 1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        engine.Observe(new(Minute(m5.CloseTimeUtc, 130, 130, 130, 130), _date, _liquidation));
        var invalid = Minute(m5.CloseTimeUtc.AddMinutes(1), 130, 130.01m, 129.75m, 130);
        Assert.Throws<ArgumentException>(() => engine.Observe(new(invalid, _date, _liquidation)));
        var snapshot = engine.Snapshot();
        Assert.True(snapshot.HasOpenPosition);
        Assert.True(snapshot.ReservedRiskUsd > 0);
        Assert.Single(snapshot.Events, e => e.Kind == "Filled");
    }

    [Fact]
    public void MissingContextAfterIndicatorWarmupIsVisibleInTheReport()
    {
        var engine = Engine();
        foreach (var bar in WarmupBars()) engine.Observe(new(bar, _date, _liquidation));
        var result = engine.Finish(WarmupBars()[^1].CloseTimeUtc);
        Assert.Contains(result.Decisions, d => d.Refusal == "ContextUnavailable");
        Assert.Empty(result.Events);
    }

    [Fact]
    public void ContextFactoryRunsOnlyAfterTheCompletedFiveMinuteBar()
    {
        var engine = Engine(false);
        var bars = WarmupBars();
        var calls = 0;
        foreach (var bar in bars.Take(bars.Count - 1))
            engine.Observe(new IctReplayFrame(bar, _date, _liquidation)
            {
                ContextFactory = _ => { calls++; return null; }
            });
        Assert.Equal(20, calls);
        var expected = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new IctReplayFrame(bars[^1], _date, _liquidation)
        {
            ContextFactory = current =>
            {
                calls++;
                Assert.Equal(expected, current);
                return Context(current, bars);
            }
        });
        Assert.Equal(21, calls);
        Assert.True(engine.Snapshot().HasPendingOrder);
    }

    [Fact]
    public void ContextFactoryFailureKeepsThePreviouslyFilledPosition()
    {
        var engine = Engine(false);
        var bars = WarmupBars();
        foreach (var bar in bars.Take(bars.Count - 1)) engine.Observe(new(bar, _date, _liquidation));
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        engine.Observe(new(bars[^1], _date, _liquidation, Context(m5, bars)));
        for (var i = 0; i < 4; i++)
            engine.Observe(new(Minute(m5.CloseTimeUtc.AddMinutes(i), 130, 130.25m, 129.75m, 130),
                _date, _liquidation));
        var last = Minute(m5.CloseTimeUtc.AddMinutes(4), 130, 130.25m, 129.75m, 130);
        var frame = new IctReplayFrame(last, _date, _liquidation)
        {
            ContextFactory = _ => throw new InvalidDataException("Contexte fictif invalide.")
        };
        Assert.Throws<InvalidDataException>(() => engine.Observe(frame));
        var snapshot = engine.Snapshot();
        Assert.True(snapshot.HasOpenPosition);
        Assert.True(snapshot.ReservedRiskUsd > 0);
        Assert.Single(snapshot.Events, e => e.Kind == "Filled");
        Assert.False(snapshot.Complete);
    }

    [Fact]
    public void RejectsTwoContextSources()
    {
        var engine = Engine();
        var bars = WarmupBars();
        var m5 = Aggregate(bars.TakeLast(5).ToArray());
        var frame = new IctReplayFrame(bars[0], _date, _liquidation, Context(m5, bars))
        {
            ContextFactory = _ => null
        };
        Assert.Throws<ArgumentException>(() => engine.Observe(frame));
    }

    [Fact]
    public void FlatPrefixCannotBePresentedAsACompleteCalendar()
    {
        var engine = Engine();
        var bar = Minute(_start, 100, 101, 99, 100);
        engine.Observe(new(bar, _date, _liquidation));
        Assert.Throws<InvalidOperationException>(() => engine.Finish(bar.CloseTimeUtc.AddMinutes(1)));
        Assert.False(engine.Snapshot().Complete);
        Assert.True(engine.Finish(bar.CloseTimeUtc).Complete);
    }

    private static IctReplayEngine Engine(bool enabled = true, bool allowMissingMinutes = false) => new(_es,
        new IctReplaySettings(50000, 250, 10000, 1000, 4, 1, 1,
            new IctRiskLimits(1000, 2000, 0.00001m, enabled)) { AllowMissingMinutes = allowMissingMinutes });

    private static List<Candle> WarmupBars()
    {
        var values = new List<(decimal High, decimal Low)>
        {
            (101, 100), (100, 99), (100, 99), (100.5m, 99.5m), (100.25m, 98), (99, 98)
        };
        values.AddRange(Enumerable.Range(6, 15).Select(i => ((decimal)(110 + i), (decimal)(109 + i))));
        var result = new List<Candle>();
        for (var i = 0; i < values.Count; i++)
        for (var minute = 0; minute < 5; minute++)
        {
            var (high, low) = values[i];
            result.Add(Minute(_start.AddMinutes(i * 5 + minute), low, high, low, high));
        }
        return result;
    }

    private static IctEntryInputs Context(Candle current, List<Candle> bars)
    {
        var h4 = new Candle(_es, _start, current.CloseTimeUtc, current.AvailableAtUtc,
            bars[0].Open, bars.Max(x => x.High), bars.Min(x => x.Low), current.Close, bars.Sum(x => x.Volume));
        var midnight = new Candle(_es, _start.AddHours(-10), current.CloseTimeUtc, current.AvailableAtUtc,
            bars[0].Open, h4.High, h4.Low, current.Close, bars.Sum(x => x.Volume));
        var day = new Candle(_es, _start.AddDays(-1), _start.AddHours(-1), _start.AddHours(-1),
            100, 103, 99, 102, 1);
        var week = new Candle(_es, _start.AddDays(-8), _start.AddDays(-1), _start.AddDays(-1),
            100, 300, 90, 101, 1);
        return new IctEntryInputs(current, h4, day, null, week, midnight, 0, current.AvailableAtUtc,
            new IctSwingTrendResult(IctTrend.Range, [], []), current.AvailableAtUtc, false, false);
    }

    private static Candle Aggregate(Candle[] bars) => new(_es, bars[0].OpenTimeUtc, bars[^1].CloseTimeUtc,
        bars[^1].AvailableAtUtc, bars[0].Open, bars.Max(x => x.High), bars.Min(x => x.Low),
        bars[^1].Close, bars.Sum(x => x.Volume));

    private static Candle Minute(
        DateTimeOffset start,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) =>
        new(_es, start, start.AddMinutes(1), start.AddMinutes(1), open, high, low, close, 1);
}
