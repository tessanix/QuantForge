using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsReplayCalendarTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2024, 1, 2, 0, 0, 0, TimeSpan.Zero);
    private static Candle Bar(int minute, decimal close = 100)
    {
        var start = _start.AddMinutes(minute);
        return new(_es, start, start.AddMinutes(1), start.AddMinutes(1), 100, 101, 99, close, 1);
    }

    private static EsReplaySession[] Calendar() =>
    [
        new(_start, _start.AddMinutes(2), _start.AddMinutes(1)),
        new(_start.AddMinutes(3), _start.AddMinutes(5), _start.AddMinutes(4))
    ];

    [Fact]
    public void CompleteSessionsProvideOnlyPreviousSessionAndExplicitBreak()
    {
        var result = EsReplayCalendar.Prepare([Bar(0), Bar(1, 101), Bar(3), Bar(4)], Calendar()).ToArray();
        Assert.Null(result[1].PriorSession);
        Assert.True(result[2].ScheduledBreak);
        Assert.Equal(101m, result[2].PriorSession!.Close);
        Assert.Equal(_start.AddMinutes(2), result[2].PriorSession!.AvailableAtUtc);
        Assert.False(result[3].ScheduledBreak);
    }

    [Fact]
    public void MissingExtraOrOverlappingSessionsFail()
    {
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare([Bar(0), Bar(3), Bar(4)], Calendar()).ToArray());
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare([Bar(0), Bar(1), Bar(2), Bar(3), Bar(4)], Calendar()).ToArray());
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare([Bar(0), Bar(1), Bar(3)], Calendar()).ToArray());
        Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare([Bar(0), Bar(1)], [Calendar()[0]]).ToArray());
    }

    [Fact]
    public void IntradayBreakPreservesTheWholePriorSessionAndMarksOnlyTheResume()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(5), _start.AddMinutes(4))
            { Breaks = [new(_start.AddMinutes(1), _start.AddMinutes(3))] },
            new(_start.AddMinutes(6), _start.AddMinutes(8), _start.AddMinutes(7))
        ];
        var afterBreak = new Candle(_es, _start.AddMinutes(3), _start.AddMinutes(4), _start.AddMinutes(4),
            100, 110, 98, 100, 2);
        var result = EsReplayCalendar.Prepare([Bar(0), afterBreak, Bar(4, 101), Bar(6), Bar(7)], sessions).ToArray();
        Assert.False(result[0].ScheduledBreak);
        Assert.True(result[1].ScheduledBreak);
        Assert.False(result[2].ScheduledBreak);
        Assert.True(result[3].ScheduledBreak);
        Assert.All(result.Take(3), minute => Assert.Null(minute.PriorSession));
        var prior = result[3].PriorSession!;
        Assert.Equal(_start, prior.OpenTimeUtc);
        Assert.Equal(_start.AddMinutes(5), prior.CloseTimeUtc);
        Assert.Equal(_start.AddMinutes(5), prior.AvailableAtUtc);
        Assert.Equal(100m, prior.Open);
        Assert.Equal(110m, prior.High);
        Assert.Equal(98m, prior.Low);
        Assert.Equal(101m, prior.Close);
        Assert.Equal(4, prior.Volume);
        Assert.Equal(prior, result[4].PriorSession);
    }

    [Fact]
    public void MultipleBreaksMarkBothResumptions()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(7), _start.AddMinutes(6))
            { Breaks = [new(_start.AddMinutes(1), _start.AddMinutes(2)), new(_start.AddMinutes(4), _start.AddMinutes(5))] },
            new(_start.AddMinutes(8), _start.AddMinutes(10), _start.AddMinutes(9))
        ];
        var result = EsReplayCalendar.Prepare([Bar(0), Bar(2), Bar(3), Bar(5), Bar(6), Bar(8), Bar(9)], sessions).ToArray();
        Assert.Equal([false, true, false, true, false, true, false], result.Select(item => item.ScheduledBreak));
        Assert.Equal(5, result[5].PriorSession!.Volume);
    }

    [Fact]
    public void AdjacentBreaksPermitLiquidationAtTheirExclusiveEnd()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(7), _start.AddMinutes(4))
            { Breaks = [new(_start.AddMinutes(1), _start.AddMinutes(2)), new(_start.AddMinutes(2), _start.AddMinutes(4))] },
            new(_start.AddMinutes(8), _start.AddMinutes(10), _start.AddMinutes(9))
        ];
        var result = EsReplayCalendar.Prepare([Bar(0), Bar(4), Bar(5), Bar(6), Bar(8), Bar(9)], sessions).ToArray();
        Assert.Equal([false, true, false, false, true, false], result.Select(item => item.ScheduledBreak));
        Assert.Equal(_start.AddMinutes(4), result[1].LiquidationBarStartUtc);
        Assert.Equal(4, result[4].PriorSession!.Volume);
    }

    [Fact]
    public void IntradayBreakRejectsAnExtraBarDuringBreakAndMissingBarsAfterIt()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(5), _start.AddMinutes(4))
            { Breaks = [new(_start.AddMinutes(1), _start.AddMinutes(3))] },
            new(_start.AddMinutes(6), _start.AddMinutes(8), _start.AddMinutes(7))
        ];
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare(
            [Bar(0), Bar(1), Bar(3), Bar(4), Bar(6), Bar(7)], sessions).ToArray());
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare(
            [Bar(0), Bar(4), Bar(6), Bar(7)], sessions).ToArray());
    }

    [Fact]
    public void InvalidIntradayBreaksAndLiquidationDuringBreakFail()
    {
        var validBreak = new EsReplayBreak(_start.AddMinutes(1), _start.AddMinutes(3));
        var invalidBreaks = new IReadOnlyList<EsReplayBreak>[]
        {
            [new(_start, _start.AddMinutes(1))],
            [new(_start.AddMinutes(3), _start.AddMinutes(5))],
            [new(_start.AddMinutes(2), _start.AddMinutes(2))],
            [new(_start.AddMinutes(1).AddSeconds(1), _start.AddMinutes(2))],
            [new(_start.AddMinutes(1).ToOffset(TimeSpan.FromHours(1)), _start.AddMinutes(2))],
            [validBreak, new(_start.AddMinutes(2), _start.AddMinutes(4))],
            [new(_start.AddMinutes(3), _start.AddMinutes(4)), validBreak],
            [null!]
        };
        foreach (var breaks in invalidBreaks)
        {
            EsReplaySession[] sessions = [
                new(_start, _start.AddMinutes(5), _start.AddMinutes(4)) { Breaks = breaks },
                new(_start.AddMinutes(6), _start.AddMinutes(8), _start.AddMinutes(7))
            ];
            Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare([], sessions).ToArray());
        }
        EsReplaySession[] liquidationDuringBreak = [
            new(_start, _start.AddMinutes(5), _start.AddMinutes(1)) { Breaks = [validBreak] },
            new(_start.AddMinutes(6), _start.AddMinutes(8), _start.AddMinutes(7))
        ];
        Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare([], liquidationDuringBreak).ToArray());
    }

    [Fact]
    public void JsonAcceptsOptionalBreaksWithExistingStrictOptions()
    {
        const string json = """
            [{"openUtc":"2024-01-02T00:00:00Z","closeUtc":"2024-01-02T00:05:00Z",
              "liquidationBarStartUtc":"2024-01-02T00:04:00Z",
              "breaks":[{"startUtc":"2024-01-02T00:01:00Z","endUtc":"2024-01-02T00:03:00Z"}]},
             {"openUtc":"2024-01-02T00:06:00Z","closeUtc":"2024-01-02T00:08:00Z",
              "liquidationBarStartUtc":"2024-01-02T00:07:00Z"}]
            """;
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        var sessions = JsonSerializer.Deserialize<EsReplaySession[]>(json, options)!;
        var result = EsReplayCalendar.Prepare([Bar(0), Bar(3), Bar(4), Bar(6), Bar(7)], sessions).ToArray();
        Assert.True(result[1].ScheduledBreak);
        Assert.Equal(3, result[3].PriorSession!.Volume);
    }

    [Fact]
    public void MissingBarsRequireExplicitOptInAndDoNotRepresentAScheduledBreak()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(6), _start.AddMinutes(4))
            { MissingBarMinutes = [_start.AddMinutes(2), _start.AddMinutes(3)] },
            new(_start.AddMinutes(7), _start.AddMinutes(9), _start.AddMinutes(8))
        ];
        Candle[] bars = [Bar(0), Bar(1), Bar(4), Bar(5), Bar(7), Bar(8)];
        Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare(bars, sessions).ToArray());

        var result = EsReplayCalendar.Prepare(bars, sessions, allowMissingBarMinutes: true).ToArray();
        Assert.Equal([false, false, true, false, false, false], result.Select(item => item.MissingBarBefore));
        Assert.Null(result[1].MissingBarMinutesBefore);
        Assert.Equal([_start.AddMinutes(2), _start.AddMinutes(3)], result[2].MissingBarMinutesBefore);
        Assert.Null(result[3].MissingBarMinutesBefore);
        Assert.Equal([false, false, false, false, true, false], result.Select(item => item.ScheduledBreak));
        Assert.Equal(_start.AddMinutes(6), result[4].PriorSession!.AvailableAtUtc);
        Assert.Equal(4, result[4].PriorSession!.Volume);
        Assert.Equal(6, result.Length);
    }

    [Fact]
    public void MissingBarsAdjacentToPauseMarkBothCausesAtResumption()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(10), _start.AddMinutes(8))
            {
                Breaks = [new(_start.AddMinutes(4), _start.AddMinutes(6))],
                MissingBarMinutes = [_start.AddMinutes(2), _start.AddMinutes(3), _start.AddMinutes(6)]
            },
            new(_start.AddMinutes(11), _start.AddMinutes(13), _start.AddMinutes(12))
        ];
        var result = EsReplayCalendar.Prepare(
            [Bar(0), Bar(1), Bar(7), Bar(8), Bar(9), Bar(11), Bar(12)], sessions, true).ToArray();
        Assert.True(result[2].MissingBarBefore);
        Assert.Equal([_start.AddMinutes(2), _start.AddMinutes(3), _start.AddMinutes(6)],
            result[2].MissingBarMinutesBefore);
        Assert.True(result[2].ScheduledBreak);
        Assert.False(result[3].MissingBarBefore);
        Assert.False(result[3].ScheduledBreak);
        Assert.True(result[5].ScheduledBreak);
        Assert.False(result[5].MissingBarBefore);
        Assert.Equal(5, result[5].PriorSession!.Volume);
    }

    [Fact]
    public void SeparateMissingIntervalsAreFlaggedAtEachResumption()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(10), _start.AddMinutes(8))
            { MissingBarMinutes = [_start.AddMinutes(2), _start.AddMinutes(6)] },
            new(_start.AddMinutes(11), _start.AddMinutes(13), _start.AddMinutes(12))
        ];
        var result = EsReplayCalendar.Prepare(
            [Bar(0), Bar(1), Bar(3), Bar(4), Bar(5), Bar(7), Bar(8), Bar(9), Bar(11), Bar(12)],
            sessions, true).ToArray();
        Assert.Equal([false, false, true, false, false, true, false, false, false, false],
            result.Select(item => item.MissingBarBefore));
        Assert.Equal([_start.AddMinutes(2)], result[2].MissingBarMinutesBefore);
        Assert.Equal([_start.AddMinutes(6)], result[5].MissingBarMinutesBefore);
        Assert.Equal([false, false, false, false, false, false, false, false, true, false],
            result.Select(item => item.ScheduledBreak));
    }

    [Fact]
    public void OptInStillRejectsPresentDeclaredMissingAndUndeclaredMissingBars()
    {
        EsReplaySession[] sessions = [
            new(_start, _start.AddMinutes(6), _start.AddMinutes(4))
            { MissingBarMinutes = [_start.AddMinutes(2)] },
            new(_start.AddMinutes(7), _start.AddMinutes(9), _start.AddMinutes(8))
        ];
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare(
            [Bar(0), Bar(1), Bar(2), Bar(3), Bar(4), Bar(5), Bar(7), Bar(8)], sessions, true).ToArray());
        Assert.Throws<InvalidDataException>(() => EsReplayCalendar.Prepare(
            [Bar(0), Bar(1), Bar(4), Bar(5), Bar(7), Bar(8)], sessions, true).ToArray());
    }

    [Fact]
    public void MissingBarDeclarationsValidateBoundariesOrderUtcAndBreaks()
    {
        var invalid = new IReadOnlyList<DateTimeOffset>[]
        {
            [_start],
            [_start.AddMinutes(9)],
            [_start.AddMinutes(10)],
            [_start.AddMinutes(8)],
            [_start.AddMinutes(2).AddSeconds(1)],
            [_start.AddMinutes(2).ToOffset(TimeSpan.FromHours(1))],
            [_start.AddMinutes(2), _start.AddMinutes(2)],
            [_start.AddMinutes(3), _start.AddMinutes(2)],
            [_start.AddMinutes(4)],
            [_start.AddMinutes(5)]
        };
        foreach (var missing in invalid)
        {
            EsReplaySession[] sessions = [
                new(_start, _start.AddMinutes(10), _start.AddMinutes(8))
                { Breaks = [new(_start.AddMinutes(4), _start.AddMinutes(6))], MissingBarMinutes = missing },
                new(_start.AddMinutes(11), _start.AddMinutes(13), _start.AddMinutes(12))
            ];
            Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare([], sessions, true).ToArray());
        }
    }

    [Fact]
    public void JsonAcceptsMissingMinutesButStrictModeStillRequiresOptIn()
    {
        const string json = """
            [{"openUtc":"2024-01-02T00:00:00Z","closeUtc":"2024-01-02T00:05:00Z",
              "liquidationBarStartUtc":"2024-01-02T00:03:00Z",
              "missingBarMinutes":["2024-01-02T00:01:00Z"]},
             {"openUtc":"2024-01-02T00:06:00Z","closeUtc":"2024-01-02T00:08:00Z",
              "liquidationBarStartUtc":"2024-01-02T00:07:00Z"}]
            """;
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        var sessions = JsonSerializer.Deserialize<EsReplaySession[]>(json, options)!;
        Candle[] bars = [Bar(0), Bar(2), Bar(3), Bar(4), Bar(6), Bar(7)];
        Assert.Throws<ArgumentException>(() => EsReplayCalendar.Prepare(bars, sessions).ToArray());
        Assert.True(EsReplayCalendar.Prepare(bars, sessions, true).ElementAt(1).MissingBarBefore);
    }
}
