using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class WeeklyOrbReplayTests
{
    private static readonly OpeningRangeBreakoutSettings Settings = new(5, 2, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions Options = new(500, 1, 0, 0, 20, 40, 0.05m);

    [Fact]
    public void WeeklyFilterRetainsSessionsAndDoesNotMoveWarmupOpportunity()
    {
        var universe = new HistoricalUniverse(["AAA"], 4, 4);
        var baseline = EquityHistoricalReplay.Run2023(Settings, Options, universe, Month);
        var weekly = EquityHistoricalReplay.Run2023(Settings, Options with { FirstSessionOfWeekOnly = true }, universe, Month);

        Assert.Equal(baseline.Sessions.Select(s => s.Date), weekly.Sessions.Select(s => s.Date));
        Assert.Equal(2, weekly.WarmupDays);
        Assert.Empty(weekly.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 5)).Trades);
        Assert.Contains(weekly.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 5)).Events,
            e => e.Kind == "EntryScheduleBlocked");
        Assert.Single(weekly.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10)).Trades);
        Assert.All(weekly.Sessions.Where(s => s.Date.DayOfWeek != DayOfWeek.Monday),
            s => Assert.Empty(s.Trades));
        var april11 = weekly.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 11));
        Assert.Equal(500m, april11.UnsettledUsd);
        Assert.Equal(500m, april11.InitialUsd);
    }

    [Fact]
    public void HolidayUsesTuesdayAndWarmupDoesNotMoveTheFirstWeek()
    {
        var result = EquityHistoricalReplay.Run2023(Settings, Options with { FirstSessionOfWeekOnly = true },
            new HistoricalUniverse(["AAA"], 1, 12), Month);
        Assert.DoesNotContain(result.Sessions.Where(s => s.Date < new DateOnly(2023, 1, 9)),
            s => s.Trades.Count != 0);
        Assert.Single(result.Sessions.Single(s => s.Date == new DateOnly(2023, 1, 17)).Trades);
        Assert.Empty(result.Sessions.Single(s => s.Date == new DateOnly(2023, 1, 18)).Trades);
        var beforeDst = result.Sessions.Single(s => s.Date == new DateOnly(2023, 3, 6));
        var afterDst = result.Sessions.Single(s => s.Date == new DateOnly(2023, 3, 13));
        Assert.Equal(14, Assert.Single(beforeDst.Events, e => e.Kind == "Filled").AtUtc.Hour);
        Assert.Equal(13, Assert.Single(afterDst.Events, e => e.Kind == "Filled").AtUtc.Hour);
        var shortDay = result.Sessions.Single(s => s.Date == new DateOnly(2023, 7, 3));
        Assert.Single(shortDay.Trades);
        Assert.Equal(17, shortDay.Events.Last().AtUtc.Hour);
    }

    [Fact]
    public void SimultaneousSignalsKeepRankingAndCandidateLimitOnEligibleDay()
    {
        var result = EquityHistoricalReplay.Run2023(Settings, Options with
        {
            InitialUsd = 2000,
            FirstSessionOfWeekOnly = true
        }, new HistoricalUniverse(["CCC", "AAA", "BBB", "DDD"], 4, 4), Month);
        var monday = result.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10));
        Assert.Equal(new[] { "AAA", "BBB", "CCC" }, monday.Trades.Select(t => t.Symbol));
        Assert.Empty(result.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 11)).Trades);
    }

    [Fact]
    public void RiskSuspensionStillAllowsProtectiveExitAndBlocksLaterSessions()
    {
        var result = EquityHistoricalReplay.Run2023(Settings, Options with
        {
            FirstSessionOfWeekOnly = true,
            FixedRoundTripUsd = 1,
            DrawdownFraction = 0.001m
        }, new HistoricalUniverse(["AAA"], 4, 4), Month);
        var monday = result.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10));
        Assert.Single(monday.Trades);
        Assert.Contains(monday.Events, e => e.Kind == "Suspended" && e.Detail == "DrawdownLimit");
        Assert.True(monday.Events.FindIndex(e => e.Kind == "Suspended") <
            monday.Events.FindIndex(e => e.Kind == "Liquidation"));
        Assert.Equal("Liquidation", monday.Trades.Single().Reason);
        Assert.Equal(0m, monday.OpenRiskEur);
        Assert.Empty(result.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 17)).Trades);
    }

    [Fact]
    public void ProtectiveStopStillExecutesAfterRiskSuspension()
    {
        static IEnumerable<HistoricalMinuteBar> StopAfterFill(string symbol, int month) => Month(symbol, month)
            .Select(b => b.Start.Day == 10 && b.Start.UtcDateTime.Hour == 13 && b.Start.Minute == 36
                ? b with { Low = 99.5m } : b);
        var result = EquityHistoricalReplay.Run2023(Settings, Options with
        {
            FirstSessionOfWeekOnly = true,
            FixedRoundTripUsd = 1,
            DrawdownFraction = 0.001m
        }, new HistoricalUniverse(["AAA"], 4, 4), StopAfterFill);
        var monday = result.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10));
        var suspended = monday.Events.FindIndex(e => e.Kind == "Suspended");
        var stop = monday.Events.FindIndex(e => e.Kind == "Stop");
        Assert.True(suspended >= 0 && stop > suspended);
        Assert.Equal("Stop", Assert.Single(monday.Trades).Reason);
        Assert.Equal(0m, monday.OpenRiskEur);
    }

    [Fact]
    public void TruncatedWeekAndIncompatibleFixedScheduleAreRejected()
    {
        var options = Options with { FirstSessionOfWeekOnly = true };
        Assert.Throws<ArgumentException>(() => EquityHistoricalReplay.Run2023(Settings, options,
            new HistoricalUniverse(["AAA"], 6, 6), Month));
        Assert.Throws<ArgumentException>(() => EquityBacktestEngine.Run(Settings, options, [],
            new SessionSchedule(5, new TimeOnly(16, 0), [360])));
    }

    [Fact]
    public void NoSignalOrInsufficientCashDoesNotMoveTheOpportunity()
    {
        static IEnumerable<HistoricalMinuteBar> NoSignal(string symbol, int month) => Month(symbol, month)
            .Select(b => b.Start.Day == 10 && b.Start.UtcDateTime.Hour == 13 && b.Start.Minute is >= 30 and < 35
                ? b with { Open = 99, Close = 98 } : b);
        var universe = new HistoricalUniverse(["AAA"], 4, 4);
        var options = Options with { FirstSessionOfWeekOnly = true };
        var noSignal = EquityHistoricalReplay.Run2023(Settings, options, universe, NoSignal);
        Assert.Empty(noSignal.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10)).Trades);
        Assert.Empty(noSignal.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 11)).Trades);
        var noCash = EquityHistoricalReplay.Run2023(Settings, options with { InitialUsd = 1 }, universe, Month);
        Assert.Empty(noCash.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10)).Trades);
        Assert.Empty(noCash.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 11)).Trades);
    }

    [Fact]
    public void NonTradingDaysStillUpdateIndicatorsAndFutureCannotChangePast()
    {
        static IEnumerable<HistoricalMinuteBar> LowVolume(string symbol, int month) => Month(symbol, month)
            .Select(b => b.Start.Day is 5 or 6 ? b with { Volume = 1000 } : b);
        static IEnumerable<HistoricalMinuteBar> FutureChange(string symbol, int month) => Month(symbol, month)
            .Select(b => b.Start.Day > 10 ? b with { Volume = 12000 } : b);
        var universe = new HistoricalUniverse(["AAA"], 4, 4);
        var options = Options with { FirstSessionOfWeekOnly = true };
        var original = EquityHistoricalReplay.Run2023(Settings, options, universe, Month);
        var changed = EquityHistoricalReplay.Run2023(Settings, options, universe, LowVolume);
        var monday = changed.Sessions.Single(s => s.Date == new DateOnly(2023, 4, 10));
        Assert.Empty(monday.Trades);
        Assert.Contains(monday.Events, e => e.Reasons != null && e.Reasons.Contains("InsufficientDailyVolume"));
        var future = EquityHistoricalReplay.Run2023(Settings, options, universe, FutureChange);
        Assert.Equal(JsonSerializer.Serialize(original.Sessions.Where(s => s.Date.Day <= 10)),
            JsonSerializer.Serialize(future.Sessions.Where(s => s.Date.Day <= 10)));
        var baseline = EquityHistoricalReplay.Run2023(Settings, Options, universe, Month);
        var explicitBaseline = EquityHistoricalReplay.Run2023(Settings, Options with { FirstSessionOfWeekOnly = false }, universe, Month);
        Assert.Equal(JsonSerializer.Serialize(baseline), JsonSerializer.Serialize(explicitBaseline));
    }

    private static IEnumerable<HistoricalMinuteBar> Month(string symbol, int month)
    {
        foreach (var date in UsEquities2023.Sessions(month))
        {
            var clock = new SessionClock(date, UsEquities2023.Schedule(date).CloseNewYork);
            for (var start = clock.OpenUtc; start < clock.CloseUtc; start = start.AddMinutes(1))
            {
                var end = start.AddMinutes(1);
                yield return start < clock.OpenUtc.AddMinutes(5)
                    ? new HistoricalMinuteBar(symbol, start, end, end, 98, 99, 96, 99, 6000)
                    : new HistoricalMinuteBar(symbol, start, end, end, 100, 100, 100, 100, 6000);
            }
        }
    }
}
