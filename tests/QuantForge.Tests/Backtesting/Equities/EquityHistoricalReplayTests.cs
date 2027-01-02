using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class EquityHistoricalReplayTests
{
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 2, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _options = new(2200, 1, 0, 0, 20, 40, 0.05m);

    private static BacktestReport Replay(IEnumerable<HistoricalMinuteBar> bars) =>
        EquityHistoricalReplay.Run2023(_settings, _options, new HistoricalUniverse(["XYZ"], 3, 3), (_, _) => bars);

    [Fact]
    public void ReplaysRegularHoursAcrossDaylightSavingTime()
    {
        var bars = March().ToArray();
        var extra = bars[0] with { Start = bars[0].Start.AddMinutes(-1) };
        var report = Replay(bars.Append(extra).Reverse());
        Assert.Equal(2, report.WarmupDays);
        Assert.Equal(21, report.Sessions.Count);
        foreach (var day in report.Sessions)
        {
            var fill = Assert.Single(day.Events, e => e.Kind == "Filled");
            Assert.Equal(new TimeSpan(day.Date.Day < 12 ? 14 : 13, 36, 0), fill.AtUtc.TimeOfDay);
            Assert.Equal(100m, fill.PriceUsd);
        }
    }

    [Fact]
    public void IntradayExtremeChangesOnlySubsequentStops()
    {
        var bars = March().ToArray();
        var index = 2 * 390 + 389;
        bars[index] = bars[index] with { High = 116 };
        var report = Replay(bars);
        Assert.Equal(99.6m, Assert.Single(report.Sessions[0].Trades).StopUsd);
        Assert.Equal(98.80m, Assert.Single(report.Sessions[1].Trades).StopUsd);
    }

    [Fact]
    public void RejectsIncompleteDuplicateAndDelayedData()
    {
        var bars = March().ToArray();
        Assert.Throws<InvalidDataException>(() => Replay(bars.Skip(390)));
        Assert.Throws<InvalidDataException>(() => Replay(bars.Skip(1)));
        Assert.Throws<InvalidDataException>(() => Replay(bars.Append(bars[0])));
        bars[4] = bars[4] with { AvailableAt = bars[4].End.AddSeconds(1) };
        Assert.Throws<InvalidDataException>(() => Replay(bars));
    }

    private static IEnumerable<HistoricalMinuteBar> March()
    {
        for (var date = new DateOnly(2023, 3, 1); date.Month == 3; date = date.AddDays(1))
        {
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            var clock = new SessionClock(date, new TimeOnly(16, 0));
            for (var i = 0; i < 390; i++)
            {
                var start = clock.OpenUtc.AddMinutes(i);
                var end = start.AddMinutes(1);
                yield return i < 5
                    ? new HistoricalMinuteBar("XYZ", start, end, end, 98, 99, 96, 99, 3000)
                    : new HistoricalMinuteBar("XYZ", start, end, end, 99.999m, 100, 99.999m, 100, 3000);
            }
        }
    }
}
