using System.Text.Json;
using System.Globalization;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuCandleV1ReplayTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 0, 0, 0, TimeSpan.Zero);
    private static readonly IchimokuReplayOptions _options = new(50000, 100, 10000, 1000, 4, 1, 1, TimeZoneInfo.Utc);

    private static EsReplaySession[] Sessions() =>
    [
        new(_start, _start.AddMinutes(2), _start.AddMinutes(1)),
        new(_start.AddMinutes(3), _start.AddMinutes(5), _start.AddMinutes(4))
    ];

    private static FuturesRollSchedule Schedule() => new([
        new("ESH3", _start, _start.AddMinutes(5), _start)
    ]);

    private static string[] Common() =>
    [
        "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume",
        "2023-01-03T00:00:00Z,2023-01-03T00:01:00Z,2023-01-03T00:01:00Z,100,101,99,100,10",
        "2023-01-03T00:01:00Z,2023-01-03T00:02:00Z,2023-01-03T00:02:00Z,100,101,99,100,10",
        "2023-01-03T00:03:00Z,2023-01-03T00:04:00Z,2023-01-03T00:04:00Z,100,101,99,100,10",
        "2023-01-03T00:04:00Z,2023-01-03T00:05:00Z,2023-01-03T00:05:00Z,100,101,99,100,10"
    ];

    private static IchimokuReplayReport Replay(IEnumerable<Candle> bars)
    {
        var minutes = EsReplayCalendar.Prepare(bars, Sessions()).Select(item => new IchimokuReplayMinute(
            item.Bar, item.PriorSession, item.LiquidationBarStartUtc, item.ScheduledBreak));
        return IchimokuReplay.Run(minutes, _options, Schedule());
    }

    [Fact]
    public void CommonFormatAndLegacyFormatProduceTheSameStrictReport()
    {
        string[] legacy =
        [
            "datetime;open;high;low;close;volume",
            "2023-01-03T00:00:00.0;100;101;99;100;10",
            "2023-01-03T00:01:00.0;100;101;99;100;10",
            "2023-01-03T00:03:00.0;100;101;99;100;10",
            "2023-01-03T00:04:00.0;100;101;99;100;10"
        ];
        var v1 = Replay(BacktestCandleCsv.Parse(Common(), _es));
        var previous = Replay(EsMinuteCsv.Parse(legacy, TimeZoneInfo.Utc, timestampIsEnd: false));
        Assert.Equal(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(v1));
        Assert.Equal("Provided", v1.ExpiryStatus);
        Assert.Equal("Strict", v1.IntrabarPolicy);
    }

    [Fact]
    public void CommonFormatAndLegacyFormatMatchAfterWarmupWithATransaction()
    {
        var signalAt = new DateTimeOffset(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
        var warmupStart = signalAt.AddMinutes(-78 * 15);
        var priorStart = warmupStart.AddMinutes(-6);
        var priorEnd = warmupStart.AddMinutes(-1);
        var end = signalAt.AddHours(1);
        EsReplaySession[] sessions =
        [
            new(priorStart, priorEnd, priorEnd.AddMinutes(-1)),
            new(warmupStart, end, end.AddMinutes(-1))
        ];
        var legacy = new List<string> { "datetime;open;high;low;close;volume" };
        var common = new List<string> { "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume" };

        void Add(
            DateTimeOffset at,
            decimal open,
            decimal high,
            decimal low,
            decimal close
        ) {
            var startText = at.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            var endText = at.AddMinutes(1).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            var values = string.Join(",", new[] { open, high, low, close }.Select(value => value.ToString(CultureInfo.InvariantCulture)));
            common.Add($"{startText}Z,{endText}Z,{endText}Z,{values},1");
            legacy.Add($"{startText}.0;{values.Replace(',', ';')};1");
        }

        for (var at = priorStart; at < priorEnd; at = at.AddMinutes(1)) Add(at, 100, 110, 90, 100);
        for (var at = warmupStart; at < signalAt; at = at.AddMinutes(1)) Add(at, 100, 100.25m, 99.75m, 100);
        Add(signalAt, 100, 101, 100, 101);
        Add(signalAt.AddMinutes(1), 101, 101, 100.5m, 101);
        Add(signalAt.AddMinutes(2), 101, 109, 101, 108.5m);
        for (var at = signalAt.AddMinutes(3); at < end; at = at.AddMinutes(1)) Add(at, 100, 100.25m, 99.75m, 100);

        IchimokuReplayReport Run(IEnumerable<Candle> bars)
        {
            var minutes = EsReplayCalendar.Prepare(bars, sessions).Select(item => new IchimokuReplayMinute(
                item.Bar, item.PriorSession, item.LiquidationBarStartUtc, item.ScheduledBreak));
            var schedule = new FuturesRollSchedule([new("ESH4", priorStart, end, priorStart)]);
            return IchimokuReplay.Run(minutes, _options, schedule);
        }

        var v1 = Run(BacktestCandleCsv.Parse(common, _es));
        var previous = Run(EsMinuteCsv.Parse(legacy, TimeZoneInfo.Utc, timestampIsEnd: false));
        Assert.NotEmpty(v1.Decisions);
        Assert.NotEmpty(v1.Trades);
        Assert.Equal(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(v1));
    }

    [Fact]
    public void StrictReplayRejectsAReportedAvailabilityAfterTheClose()
    {
        var rows = Common();
        rows[1] = rows[1].Replace("00:01:00Z,100", "00:01:01Z,100");
        Assert.Throws<InvalidDataException>(() => Replay(BacktestCandleCsv.Parse(rows, _es)));
    }
}
