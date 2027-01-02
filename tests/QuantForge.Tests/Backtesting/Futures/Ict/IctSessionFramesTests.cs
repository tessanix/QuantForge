using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctSessionFramesTests
{
    private static readonly Instrument _instrument = new("ES", "XCME", "USD", 0.25m);

    [Fact]
    public void FramesRetainChronologyCalendarContextAndLiquidation()
    {
        var sessions = WinterSessions();
        var frames = IctSessionFrames.Prepare(Minutes(sessions), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray();
        Assert.Equal(2 * 23 * 60, frames.Length);
        Assert.False(frames[0].ScheduledBreakBefore);
        var second = frames.Single(f => f.Bar.OpenTimeUtc == sessions[1].OpenUtc);
        Assert.True(second.ScheduledBreakBefore);
        Assert.Equal("ESH3", second.ExpiryId);
        Assert.Equal(Utc(2023, 1, 9, 21, 45), second.LiquidationTimeUtc);
        Assert.All(frames, f => Assert.Null(f.Context));
        var m5Aggregator = new IctFiveMinuteAggregator();
        IctEntryInputs? current = null;
        foreach (var frame in frames)
        {
            if (frame.ScheduledBreakBefore) m5Aggregator = new IctFiveMinuteAggregator();
            var m5 = m5Aggregator.Observe(frame.Bar, frame.Bar.CloseTimeUtc);
            if (m5 is null) continue;
            Assert.NotNull(frame.ContextFactory);
            var observed = frame.ContextFactory(m5);
            if (frame.Bar.OpenTimeUtc < sessions[0].CloseUtc) Assert.Null(observed);
            if (frame.Bar.CloseTimeUtc == Utc(2023, 1, 9, 15, 5)) current = observed;
        }
        Assert.NotNull(current);
        Assert.Equal(Utc(2023, 1, 9, 15), current.CurrentM5.OpenTimeUtc);
        Assert.Equal(Utc(2023, 1, 9, 15), current.PartialH4.OpenTimeUtc);
        Assert.Equal(Utc(2023, 1, 9, 5), current.SinceMidnight.OpenTimeUtc);
        Assert.Equal(sessions[0].OpenUtc, current.PreviousDay.OpenTimeUtc);
        Assert.Equal(sessions[0].CloseUtc, current.PreviousWeek.CloseTimeUtc);
        Assert.Null(frames[0].HighBeforeLow);
    }

    [Fact]
    public void LiquidationUsesNewYorkClockAcrossDaylightSaving()
    {
        var sessions = new[]
        {
            Session(new DateOnly(2023, 3, 10), Utc(2023, 3, 9, 23), Utc(2023, 3, 10, 22), true, true),
            Session(new DateOnly(2023, 3, 13), Utc(2023, 3, 12, 22), Utc(2023, 3, 13, 21), true, false)
        };
        var frames = IctSessionFrames.Prepare(Minutes(sessions), sessions, IctCalendarBasis.Hypothetical, "ESH3");
        Assert.Equal(Utc(2023, 3, 10, 21, 45), frames.First().LiquidationTimeUtc);
        Assert.Equal(Utc(2023, 3, 13, 20, 45),
            frames.First(f => f.Bar.OpenTimeUtc == sessions[1].OpenUtc).LiquidationTimeUtc);
    }

    [Fact]
    public void MissingDuplicateAndOutsideMinutesAreRejected()
    {
        var sessions = WinterSessions();
        var bars = Minutes(sessions).ToArray();
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            bars.Where((_, i) => i != 3), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray());
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            bars.Take(3).Concat(bars.Skip(2)), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray());
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            bars.Append(Minute(sessions[^1].CloseUtc)), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray());
    }

    [Fact]
    public void CoverageCountsMissingSlotsAndIncludesWarmupWithoutCountingNights()
    {
        var sessions = WinterSessions();
        var gap = Utc(2023, 1, 9, 16);
        var bars = Minutes(sessions).Where(b => b.OpenTimeUtc < gap || b.OpenTimeUtc >= gap.AddMinutes(10));
        var settings = new IctReplaySettings(2200, 22, 10000, 1000, 4, 1, 1,
            new IctRiskLimits(22, 44, 0.05m)) { AllowMissingMinutes = true };
        var engine = new IctReplayEngine(_instrument, settings);
        Assert.Null(engine.Snapshot().ContextCoverage.ReadyFraction);
        foreach (var frame in IctSessionFrames.Prepare(bars, sessions, IctCalendarBasis.Hypothetical, "ESH3", true))
            engine.Observe(frame);
        var result = engine.Finish(sessions[^1].CloseUtc);
        Assert.Equal(new IctContextCoverage(73, 0), result.Sessions[0].ContextCoverage);
        Assert.Equal(new IctContextCoverage(73, 12), result.Sessions[1].ContextCoverage);
        Assert.Equal(12m / 146, result.ContextCoverage.ReadyFraction);
        Assert.Empty(result.Events);
    }

    [Fact]
    public void ExploratoryGapRequiresFreshContextAndCompleteIndicators()
    {
        var sessions = WinterSessions();
        var gap = Utc(2023, 1, 9, 3, 58);
        var bars = Minutes(sessions).Where(b => b.OpenTimeUtc < gap || b.OpenTimeUtc >= gap.AddMinutes(5));
        var settings = new IctReplaySettings(2200, 22, 10000, 1000, 4, 1, 1,
            new IctRiskLimits(22, 44, 0.05m)) { AllowMissingMinutes = true };
        var engine = new IctReplayEngine(_instrument, settings);
        foreach (var frame in IctSessionFrames.Prepare(bars, sessions, IctCalendarBasis.Hypothetical, "ESH3", true))
            engine.Observe(frame);
        var result = engine.Finish(sessions[^1].CloseUtc);
        var incident = Assert.Single(result.MissingMinuteGaps!);
        Assert.Equal(gap, incident.StartUtc);
        Assert.Equal(gap.AddMinutes(5), incident.ResumedAtUtc);
        // H4 suivant à 02 h New York, après minuit et les 21 M5 nécessaires.
        Assert.Equal(Utc(2023, 1, 9, 7, 5), incident.ContextReadyAtUtc);
        Assert.DoesNotContain(result.Decisions, d => d.AtUtc >= gap && d.AtUtc < incident.ContextReadyAtUtc &&
            d.Signal is not null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1365)]
    [InlineData(1379)]
    public void ExploratoryModeStillRequiresSessionBoundariesAndLiquidation(int index)
    {
        var sessions = WinterSessions();
        var bars = Minutes(sessions).Where((_, i) => i != index);
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            bars, sessions, IctCalendarBasis.Hypothetical, "ESH3", true).ToArray());
    }

    [Fact]
    public void RefusesInternalBreakAndLiquidationOutsideSession()
    {
        var sessions = WinterSessions();
        sessions[0] = sessions[0] with
        {
            Breaks = [new IctContextBreak(Utc(2023, 1, 6, 4), Utc(2023, 1, 6, 5))]
        };
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            Minutes(sessions), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray());
        sessions = WinterSessions();
        sessions[0] = sessions[0] with { CloseUtc = Utc(2023, 1, 6, 21) };
        Assert.Throws<InvalidDataException>(() => IctSessionFrames.Prepare(
            Minutes(sessions), sessions, IctCalendarBasis.Hypothetical, "ESH3").ToArray());
    }

    [Fact]
    public void RejectsMinuteUnavailableAtCloseOrWithOffTickPrices()
    {
        var sessions = WinterSessions();
        var first = sessions[0].OpenUtc;
        var unavailable = new Candle(_instrument, first, first.AddMinutes(1), first.AddMinutes(2),
            100, 100.25m, 99.75m, 100, 1);
        var offTick = new Candle(_instrument, first, first.AddMinutes(1), first.AddMinutes(1),
            100, 100.3m, 99.75m, 100, 1);
        var unavailableFrame = IctSessionFrames.Prepare(new[] { unavailable }.Concat(Minutes(sessions).Skip(1)),
            sessions, IctCalendarBasis.Hypothetical, "ESH3").First();
        var offTickFrame = IctSessionFrames.Prepare(new[] { offTick }.Concat(Minutes(sessions).Skip(1)),
            sessions, IctCalendarBasis.Hypothetical, "ESH3").First();
        Assert.Throws<ArgumentException>(() => new IctFiveMinuteAggregator()
            .Observe(unavailableFrame.Bar, unavailableFrame.Bar.CloseTimeUtc));
        Assert.Throws<ArgumentException>(() => new IctFiveMinuteAggregator()
            .Observe(offTickFrame.Bar, offTickFrame.Bar.CloseTimeUtc));
    }

    private static IctContextSession[] WinterSessions() =>
    [
        Session(new DateOnly(2023, 1, 6), Utc(2023, 1, 5, 23), Utc(2023, 1, 6, 22), true, true),
        Session(new DateOnly(2023, 1, 9), Utc(2023, 1, 8, 23), Utc(2023, 1, 9, 22), true, false)
    ];

    private static IctContextSession Session(
        DateOnly tradingDate,
        DateTimeOffset open,
        DateTimeOffset close,
        bool startsWeek,
        bool endsWeek
    ) => new(tradingDate, open, close, open.AddDays(-1), startsWeek, endsWeek, []);

    private static IEnumerable<Candle> Minutes(IEnumerable<IctContextSession> sessions)
    {
        foreach (var session in sessions)
        for (var start = session.OpenUtc; start < session.CloseUtc; start = start.AddMinutes(1))
            yield return Minute(start);
    }

    private static Candle Minute(DateTimeOffset start) => new(_instrument, start, start.AddMinutes(1),
        start.AddMinutes(1), 100, 100.25m, 99.75m, 100, 1);

    private static DateTimeOffset Utc(
        int year,
        int month,
        int day,
        int hour,
        int minute = 0
    ) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);
}
