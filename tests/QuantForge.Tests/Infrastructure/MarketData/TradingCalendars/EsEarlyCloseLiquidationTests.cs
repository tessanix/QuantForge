using QuantForge.Infrastructure.MarketData;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsEarlyCloseLiquidationTests
{
    private static readonly DateTimeOffset _open = new(2023, 4, 6, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _close = new(2023, 4, 7, 13, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _usual = new(2023, 4, 7, 20, 40, 0, TimeSpan.Zero);

    [Fact]
    public void EarlyCloseIsTwentyMinutesBeforeClose()
    {
        Assert.Equal(_close.AddMinutes(-20), EsEarlyCloseLiquidation.Select(_open, _close, _usual, _open, []));
    }

    [Fact]
    public void NormalSessionKeepsTheUsualTime()
    {
        var close = new DateTimeOffset(2023, 4, 7, 21, 0, 0, TimeSpan.Zero);
        Assert.Equal(_usual, EsEarlyCloseLiquidation.Select(_open, close, _usual, _open.AddDays(-1), []));
    }

    [Fact]
    public void ApplyingVariantRequiresKnownScheduleAndFixedUsualTime()
    {
        var session = new EsReplaySession(_open, _close, _usual);
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Apply(session));
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Apply(
            session with { ScheduleKnownAtUtc = _open.AddMinutes(1) }));
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Apply(
            session with { ScheduleKnownAtUtc = _open, LiquidationBarStartUtc = _usual.AddMinutes(-1) }));
        var result = EsEarlyCloseLiquidation.Apply(session with { ScheduleKnownAtUtc = _open });
        Assert.Equal(_close.AddMinutes(-20), result.LiquidationBarStartUtc);
        Assert.Equal(_open, result.OpenUtc);
        Assert.Equal(_close, result.CloseUtc);
    }

    [Fact]
    public void ApplyingVariantRejectsSessionSpanningAnEarlierDailyLiquidation()
    {
        var open = new DateTimeOffset(2023, 11, 22, 23, 0, 0, TimeSpan.Zero);
        var close = new DateTimeOffset(2023, 11, 24, 18, 15, 0, TimeSpan.Zero);
        var usual = new DateTimeOffset(2023, 11, 24, 20, 40, 0, TimeSpan.Zero);
        var session = new EsReplaySession(open, close, usual) { ScheduleKnownAtUtc = open };
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Apply(session));
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(open, close, usual, open, []));
    }

    [Fact]
    public void RejectsUnknownScheduleNonUtcOrTooShortSession()
    {
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(_open, _close, _usual, _open.AddTicks(1), []));
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(_open.ToOffset(TimeSpan.FromHours(1)), _close, _usual, _open, []));
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(_open, _open.AddMinutes(19), _usual, _open, []));
    }

    [Fact]
    public void RejectsLiquidationInsidePauseButAllowsItsExclusiveEnd()
    {
        var candidate = _close.AddMinutes(-20);
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(
            _open, _close, _usual, _open, [new(candidate, candidate.AddMinutes(1))]));
        Assert.Equal(candidate, EsEarlyCloseLiquidation.Select(
            _open, _close, _usual, _open, [new(candidate.AddMinutes(-1), candidate)]));
    }

    [Fact]
    public void RejectsOverlappingPauses()
    {
        Assert.Throws<ArgumentException>(() => EsEarlyCloseLiquidation.Select(
            _open, _close, _usual, _open,
            [new(_open.AddMinutes(1), _open.AddMinutes(3)), new(_open.AddMinutes(2), _open.AddMinutes(4))]));
    }

    [Fact]
    public void ReducedSessionStillContributesPricesAfterLiquidationToTheNextPivot()
    {
        var open = new DateTimeOffset(2023, 4, 7, 12, 0, 0, TimeSpan.Zero);
        var close = open.AddMinutes(30);
        var liquidation = EsEarlyCloseLiquidation.Select(open, close, _usual, open, []);
        var secondOpen = close.AddMinutes(1);
        EsReplaySession[] sessions =
        [
            new(open, close, liquidation),
            new(secondOpen, secondOpen.AddMinutes(2), secondOpen.AddMinutes(1))
        ];
        var instrument = new Instrument("ES", "CME", "USD", 0.25m);
        Candle Bar(DateTimeOffset start, decimal high) =>
            new(instrument, start, start.AddMinutes(1), start.AddMinutes(1), 100, high, 99, 100, 1);
        var bars = Enumerable.Range(0, 30).Select(i => Bar(open.AddMinutes(i), i == 20 ? 105 : 101))
            .Concat([Bar(secondOpen, 101), Bar(secondOpen.AddMinutes(1), 101)]);
        var prepared = EsReplayCalendar.Prepare(bars, sessions).ToArray();
        Assert.Equal(open.AddMinutes(10), liquidation);
        Assert.Equal(105m, prepared[30].PriorSession!.High);
        Assert.Equal(30, prepared[30].PriorSession!.Volume);
    }
}
