using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuRiskIndependentTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);

    [Fact]
    public void RiskLimitJsonAcceptsExplicitSwitchAndDefaultsToEnabled()
    {
        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var enabled = JsonSerializer.Deserialize<IchimokuRiskLimits>(
            "{\"dailyLossUsd\":10,\"weeklyLossUsd\":20,\"drawdownFraction\":0.05}", jsonOptions);
        var disabled = JsonSerializer.Deserialize<IchimokuRiskLimits>(
            "{\"dailyLossUsd\":10,\"weeklyLossUsd\":20,\"drawdownFraction\":0.05,\"drawdownLimitEnabled\":false}", jsonOptions);
        Assert.True(enabled!.DrawdownLimitEnabled);
        Assert.False(disabled!.DrawdownLimitEnabled);
    }

    [Theory]
    [InlineData(true, "DrawdownLimit")]
    [InlineData(false, null)]
    public void DrawdownSwitchDoesNotBlockProtectiveExit(bool enabled, string? expectedReason)
    {
        var start = _signalAt.AddMinutes(-1170);
        var prior = new Candle(_es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        var liquidation = _signalAt.AddHours(1);
        IchimokuReplayMinute Frame(DateTimeOffset t, decimal open, decimal high, decimal low, decimal close)
        {
            var candle = new Candle(_es, t, t.AddMinutes(1), t.AddMinutes(1), open, high, low, close, 1);
            return new(candle, prior, liquidation);
        }

        IEnumerable<IchimokuReplayMinute> Bars()
        {
            for (var t = start; t < _signalAt; t = t.AddMinutes(1))
                yield return Frame(t, 100, 100.25m, 99.75m, 100);
            yield return Frame(_signalAt, 100, 101, 100, 101);
            yield return Frame(_signalAt.AddMinutes(1), 101, 101, 100.50m, 100.50m);
            yield return Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.50m);
        }

        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc)
        {
            RiskLimits = new IchimokuRiskLimits(1000, 2000, 0.00004m) { DrawdownLimitEnabled = enabled }
        };
        var report = IchimokuReplay.Run(Bars(), options);
        Assert.Equal(expectedReason, report.RiskEvents.FirstOrDefault(e => e.Reason is not null)?.Reason);
        Assert.Equal(50037.75m, report.BalanceUsd);
        Assert.Single(report.Trades);
    }

    [Fact]
    public void WeeklyBoundaryDominatesDailyAndResetsOnNextIsoWeek()
    {
        var monitor = new LossLimitMonitor(1000, 1, 10, 20, 0.5m);
        var monday = new DateOnly(2024, 1, 1);
        monitor.BeginDay(monday, 1000);
        Assert.Null(monitor.Observe(990.01m));
        Assert.Equal("DailyLossLimit", monitor.Observe(990m));
        monitor.BeginDay(monday.AddDays(1), 990m);
        Assert.Null(monitor.Observe(980.01m));
        Assert.Equal("WeeklyLossLimit", monitor.Observe(980m));
        monitor.BeginDay(monday.AddDays(2), 1000m);
        Assert.Equal("WeeklyLossLimit", monitor.Observe(1000m));
        monitor.BeginDay(monday.AddDays(7), 1000m);
        Assert.Null(monitor.Observe(1000m));
    }

    [Fact]
    public void ExactDrawdownPersistsAcrossWeeksEvenAfterRecovery()
    {
        var monitor = new LossLimitMonitor(1000, 1, 500, 700, 0.05m);
        var monday = new DateOnly(2024, 1, 1);
        monitor.BeginDay(monday, 1000);
        Assert.Null(monitor.Observe(1100m));
        Assert.Null(monitor.Observe(1045.01m));
        Assert.Equal("DrawdownLimit", monitor.Observe(1045m));
        monitor.BeginDay(monday.AddDays(7), 1200m);
        Assert.Equal("DrawdownLimit", monitor.Observe(1200m));
    }

    [Fact]
    public void LatentLossAtCloseSuspendsEntryWithoutBlockingProtectiveTarget()
    {
        var start = _signalAt.AddMinutes(-1170);
        var prior = new Candle(_es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        var liquidation = _signalAt.AddHours(1);
        IchimokuReplayMinute Frame(
            DateTimeOffset t,
            decimal open,
            decimal high,
            decimal low,
            decimal close
        ) {
            var candle = new Candle(_es, t, t.AddMinutes(1), t.AddMinutes(1), open, high, low, close, 1);
            return new(candle, prior, liquidation);
        }

        IEnumerable<IchimokuReplayMinute> Bars()
        {
            for (var t = start; t < _signalAt; t = t.AddMinutes(1))
                yield return Frame(t, 100, 100.25m, 99.75m, 100);
            yield return Frame(_signalAt, 100, 101, 100, 101);
            // Entry at 100.75, close 100.50. MES loss 1.25 plus 1 USD fees = 2.25.
            yield return Frame(_signalAt.AddMinutes(1), 101, 101, 100.50m, 100.50m);
            yield return Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.50m);
        }

        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc)
        {
            RiskLimits = new IchimokuRiskLimits(2.25m, 1000m, 0.5m)
        };
        var report = IchimokuReplay.Run(Bars(), options);
        var risk = Assert.Single(report.RiskEvents, e => e.Reason == "DailyLossLimit");
        Assert.Equal(_signalAt.AddMinutes(2), risk.AtUtc);
        Assert.Equal(49997.75m, risk.EquityUsd);
        Assert.Equal(50037.75m, Assert.Single(report.Trades).NetUsd + 50000m);
        Assert.Equal(50037.75m, report.BalanceUsd);
    }

    [Fact]
    public void IntraminuteLowBeforeOrAfterFillIsNotUsedAsKnownClose()
    {
        var start = _signalAt.AddMinutes(-1170);
        var prior = new Candle(_es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        var liquidation = _signalAt.AddHours(1);
        IchimokuReplayMinute Frame(
            DateTimeOffset t,
            decimal open,
            decimal high,
            decimal low,
            decimal close
        ) {
            var candle = new Candle(_es, t, t.AddMinutes(1), t.AddMinutes(1), open, high, low, close, 1);
            return new(candle, prior, liquidation);
        }

        IEnumerable<IchimokuReplayMinute> Bars()
        {
            for (var t = start; t < _signalAt; t = t.AddMinutes(1))
                yield return Frame(t, 100, 100.25m, 99.75m, 100);
            yield return Frame(_signalAt, 100, 101, 100, 101);
            // The low occurs at an unknown time; the known close is above entry.
            yield return Frame(_signalAt.AddMinutes(1), 101, 101, 95, 101);
            yield return Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.50m);
        }

        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc)
        {
            RiskLimits = new IchimokuRiskLimits(2.25m, 1000m, 0.5m)
        };
        var report = IchimokuReplay.Run(Bars(), options);
        Assert.DoesNotContain(report.RiskEvents, e => e.Reason is not null);
        Assert.Equal(50037.75m, report.BalanceUsd);
    }
}
