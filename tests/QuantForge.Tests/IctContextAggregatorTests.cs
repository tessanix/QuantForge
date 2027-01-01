using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctContextAggregatorTests
{
    private static readonly Instrument _es = new("ES", "XCME", "USD", 0.25m);
    private static DateTimeOffset Utc(int day, int hour, int minute = 0) => new(2023, 1, day, hour, minute, 0, TimeSpan.Zero);

    private static IctContextSession[] Calendar() =>
    [
        new(new DateOnly(2023, 1, 6), Utc(6, 23), Utc(6, 23, 10), Utc(6, 22), true, true, []),
        new(new DateOnly(2023, 1, 9), Utc(9, 5), Utc(9, 15, 15), Utc(9, 4), true, false, [])
    ];

    private static Candle Bar(DateTimeOffset start, decimal price = 100) =>
        new(_es, start, start.AddMinutes(5), start.AddMinutes(5), price, price + 0.25m,
            price - 0.25m, price, 10);

    [Fact]
    public void UsesOnlyClosedPriorSessionsAndPriorWeekAndSeedsAnchorsAtNewYorkBoundaries()
    {
        var context = new IctContextAggregator(Calendar(), IctCalendarBasis.Hypothetical);
        Assert.Null(context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5)));
        Assert.Null(context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10)));
        IctContextSnapshot? snapshot = null;
        for (var start = Utc(9, 5); start <= Utc(9, 15); start = start.AddMinutes(5))
            snapshot = context.Observe(Bar(start), start.AddMinutes(5));
        Assert.NotNull(snapshot);
        Assert.Equal(Utc(9, 15), snapshot.PartialH4.OpenTimeUtc);
        Assert.Equal(Utc(9, 5), snapshot.SinceMidnight.OpenTimeUtc);
        Assert.Equal(Utc(6, 23), snapshot.PreviousDay.OpenTimeUtc);
        Assert.Equal(Utc(6, 23, 10), snapshot.PreviousDay.CloseTimeUtc);
        Assert.Equal(snapshot.PreviousDay, snapshot.PreviousWeek);
        Assert.Null(snapshot.EarlierDay);
        Assert.Equal(IctCalendarBasis.Hypothetical, snapshot.CalendarBasis);
    }

    [Fact]
    public void RefusesFutureDataAndMissingOrDuplicatedMinutesWithoutAdvancing()
    {
        var context = new IctContextAggregator(Calendar(), IctCalendarBasis.Hypothetical);
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 4)));
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10)));
        Assert.Null(context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5)));
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5)));
        Assert.Null(context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10)));
    }

    [Fact]
    public void MissingSlotMustBeNextClosedAndReportedInOrder()
    {
        var context = new IctContextAggregator(Calendar(), IctCalendarBasis.Hypothetical);
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteFiveMinutes(Utc(6, 23), Utc(6, 23, 4)));
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteFiveMinutes(Utc(6, 23, 5), Utc(6, 23, 10)));
        context.SkipIncompleteFiveMinutes(Utc(6, 23), Utc(6, 23, 11));
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteFiveMinutes(Utc(6, 23), Utc(6, 23, 11)));
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteFiveMinutes(Utc(6, 23, 5), Utc(6, 23, 10)));
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10)));
        context.SkipIncompleteFiveMinutes(Utc(6, 23, 5), Utc(6, 23, 11));
        Assert.Null(context.Observe(Bar(Utc(9, 5)), Utc(9, 5, 5)));
    }

    [Fact]
    public void ResumeRequiresScheduledSlotAndSkipsOnlyElapsedSlots()
    {
        var context = new IctContextAggregator(Calendar(), IctCalendarBasis.Hypothetical);
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteBefore(Utc(7, 5), Utc(7, 5, 5)));
        Assert.Throws<ArgumentException>(() => context.SkipIncompleteBefore(Utc(9, 5), Utc(6, 23, 10)));
        Assert.Null(context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5)));
        context.SkipIncompleteBefore(Utc(9, 5, 5), Utc(9, 5, 10));
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(9, 5)), Utc(9, 5, 10)));
        Assert.Null(context.Observe(Bar(Utc(9, 5, 5)), Utc(9, 5, 10)));
        context.SkipIncompleteBefore(Utc(9, 5, 10), Utc(9, 5, 15));
        Assert.Null(context.Observe(Bar(Utc(9, 5, 10)), Utc(9, 5, 15)));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(6, 55)]
    [InlineData(7, 5)]
    public void GapInvalidatesOnlyAffectedReferencesUntilTheirNextCompletePeriod(int hour, int minute)
    {
        // Minuit à New York correspond à 05 h UTC et le premier nouvel ancrage H4 à 07 h UTC.
        IctContextSession Session(int day, bool starts, bool ends) =>
            new(new DateOnly(2023, 1, day), Utc(day, 5), Utc(day, 7, 10), Utc(day, 4), starts, ends, []);
        var context = new IctContextAggregator(
            [Session(6, true, true), Session(9, true, false), Session(10, false, false),
             Session(11, false, true), Session(16, true, true), Session(23, true, false)],
            IctCalendarBasis.Hypothetical);
        IctContextSnapshot? EndOfDay(int day)
        {
            IctContextSnapshot? result = null;
            for (var start = Utc(day, 5); start < Utc(day, 7, 10); start = start.AddMinutes(5))
            {
                if (start == Utc(9, hour, minute))
                {
                    context.SkipIncompleteFiveMinutes(start, start.AddMinutes(5));
                    result = null;
                }
                else result = context.Observe(Bar(start), start.AddMinutes(5));
            }
            return result;
        }

        Assert.Null(EndOfDay(6));
        Assert.Null(EndOfDay(9));
        Assert.Null(EndOfDay(10));
        var current = EndOfDay(11);
        Assert.NotNull(current);
        Assert.Equal(Utc(10, 5), current.PreviousDay.OpenTimeUtc);
        Assert.Null(current.EarlierDay);
        Assert.Equal(Utc(6, 5), current.PreviousWeek.OpenTimeUtc);
        Assert.Null(EndOfDay(16));
        var recovered = EndOfDay(23);
        Assert.NotNull(recovered);
        Assert.Equal(Utc(16, 5), recovered.PreviousWeek.OpenTimeUtc);
        Assert.Equal(Utc(11, 5), recovered.EarlierDay!.OpenTimeUtc);
        Assert.Equal(Utc(23, 7), recovered.PartialH4.OpenTimeUtc);
        Assert.Equal(Utc(23, 5), recovered.SinceMidnight.OpenTimeUtc);
    }

    [Fact]
    public void RejectsUnattestedWeekStartAndLateSchedule()
    {
        var sessions = Calendar();
        sessions[0] = sessions[0] with { StartsWeek = false };
        Assert.Throws<ArgumentException>(() => new IctContextAggregator(sessions, IctCalendarBasis.Hypothetical));
        sessions = Calendar();
        sessions[1] = sessions[1] with { ScheduleKnownAtUtc = Utc(9, 5, 5) };
        Assert.Throws<ArgumentException>(() => new IctContextAggregator(sessions, IctCalendarBasis.Hypothetical));
    }

    [Fact]
    public void OnlyDeclaredBreakCanBeSkippedAndUnknownInstrumentIsRejected()
    {
        var sessions = Calendar();
        sessions[0] = sessions[0] with
        {
            CloseUtc = Utc(6, 23, 20),
            Breaks = [new IctContextBreak(Utc(6, 23, 5), Utc(6, 23, 15))]
        };
        var context = new IctContextAggregator(sessions, IctCalendarBasis.Attested);
        Assert.Null(context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5)));
        Assert.Throws<ArgumentException>(() => context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10)));
        var wrong = new Candle(new Instrument("NQ", "XCME", "USD", 0.25m), Utc(6, 23, 15),
            Utc(6, 23, 20), Utc(6, 23, 20), 100, 100.25m, 99.75m, 100, 1);
        Assert.Throws<ArgumentException>(() => context.Observe(wrong, Utc(6, 23, 20)));
        Assert.Null(context.Observe(Bar(Utc(6, 23, 15)), Utc(6, 23, 20)));
    }

    [Fact]
    public void FutureBarsCannotModifyAnAlreadyReturnedSnapshot()
    {
        var context = new IctContextAggregator(Calendar(), IctCalendarBasis.Hypothetical);
        context.Observe(Bar(Utc(6, 23)), Utc(6, 23, 5));
        context.Observe(Bar(Utc(6, 23, 5)), Utc(6, 23, 10));
        IctContextSnapshot? snapshot = null;
        for (var start = Utc(9, 5); start <= Utc(9, 15); start = start.AddMinutes(5))
            snapshot = context.Observe(Bar(start), start.AddMinutes(5));
        Assert.NotNull(snapshot);
        var frozenH4 = snapshot.PartialH4;
        var frozenMidnight = snapshot.SinceMidnight;
        var later = context.Observe(Bar(Utc(9, 15, 5), 200), Utc(9, 15, 10));
        Assert.Equal(100.25m, frozenH4.High);
        Assert.Equal(100.25m, frozenMidnight.High);
        Assert.Equal(200.25m, later!.PartialH4.High);
        Assert.Equal(200.25m, later.SinceMidnight.High);
    }

    [Fact]
    public void IsoWeekBoundariesUseWeekYearAcrossNewYear()
    {
        var dec30 = new DateTimeOffset(2022, 12, 30, 0, 0, 0, TimeSpan.Zero);
        var jan1 = new DateTimeOffset(2023, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var jan2 = new DateTimeOffset(2023, 1, 2, 0, 0, 0, TimeSpan.Zero);
        IctContextSession Session(DateOnly date, DateTimeOffset open, bool starts, bool ends) =>
            new(date, open, open.AddMinutes(5), open.AddHours(-1), starts, ends, []);
        var sessions = new[]
        {
            Session(new DateOnly(2022, 12, 30), dec30, true, false),
            Session(new DateOnly(2023, 1, 1), jan1, false, true),
            Session(new DateOnly(2023, 1, 2), jan2, true, false)
        };
        var context = new IctContextAggregator(sessions, IctCalendarBasis.Hypothetical);
        Assert.Null(context.Observe(Bar(dec30), dec30.AddMinutes(5)));
        Assert.Null(context.Observe(Bar(jan1), jan1.AddMinutes(5)));
        Assert.Null(context.Observe(Bar(jan2), jan2.AddMinutes(5)));
        sessions[1] = sessions[1] with { StartsWeek = true };
        Assert.Throws<ArgumentException>(() => new IctContextAggregator(sessions, IctCalendarBasis.Hypothetical));
    }
}
