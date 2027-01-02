using QuantForge.Core.Risk;
using Xunit;

namespace QuantForge.Tests;

public class LossGuardTests
{
    private static readonly DateOnly Monday = new(2025, 12, 29);
    private readonly LossLimitMonitor _guard = new(2000m, 1.1m, 20m, 40m, 0.05m);

    [Fact]
    public void DailyLockSurvivesRecoveryAndDuplicateSessionUntilNextDay()
    {
        _guard.BeginDay(Monday, 2000);
        Assert.Null(_guard.Observe(1978.01m));
        Assert.Equal("DailyLossLimit", _guard.Observe(1978));
        _guard.BeginDay(Monday, 2000);
        Assert.Equal("DailyLossLimit", _guard.Observe(2000));
        _guard.BeginDay(Monday.AddDays(1), 2000);
        Assert.Null(_guard.Observe(2000));
    }

    [Fact]
    public void WeeklyLockSurvivesNewYearWithinIsoWeek()
    {
        _guard.BeginDay(Monday, 2000);
        _guard.BeginDay(Monday.AddDays(1), 1978);
        Assert.Null(_guard.Observe(1956.01m));
        Assert.Equal("WeeklyLossLimit", _guard.Observe(1956));
        _guard.BeginDay(new DateOnly(2026, 1, 2), 2000);
        Assert.Equal("WeeklyLossLimit", _guard.Observe(2000));
        _guard.BeginDay(Monday.AddDays(7), 2000);
        Assert.Null(_guard.Observe(2000));
    }

    [Fact]
    public void DrawdownUsesIntradayPeakAndRemainsLockedAfterRecovery()
    {
        _guard.BeginDay(Monday, 2000);
        _guard.Observe(2200);
        _guard.BeginDay(Monday.AddDays(7), 2090);
        Assert.Equal("DrawdownLimit", _guard.Observe(2200));
        _guard.BeginDay(Monday.AddDays(14), 2300);
        Assert.Equal("DrawdownLimit", _guard.Observe(2300));
    }

    [Fact]
    public void RequiresOrderedSessionsAndValidThresholds()
    {
        Assert.Throws<InvalidOperationException>(() => _guard.Observe(2000));
        _guard.BeginDay(Monday, 2000);
        Assert.Throws<ArgumentException>(() => _guard.BeginDay(Monday.AddDays(-1), 2000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LossLimitMonitor(2000, 1, 20, 40, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LossLimitMonitor(2000, 0, 20, 40, 0.05m));
    }

    [Fact]
    public void DisabledDrawdownKeepsPeakAndDoesNotDisableDailyOrWeeklyLocks()
    {
        var guard = new LossLimitMonitor(2000, 1, 200, 300, 0.05m, drawdownLimitEnabled: false);
        guard.BeginDay(Monday, 2000);
        Assert.Null(guard.Observe(2200));
        Assert.Null(guard.Observe(2090));
        Assert.Equal(2200, guard.PeakUsd);
        Assert.Equal("DailyLossLimit", guard.Observe(1800));
        guard.BeginDay(Monday.AddDays(1), 1800);
        Assert.Null(guard.Observe(1700.01m));
        Assert.Equal("WeeklyLossLimit", guard.Observe(1700));
        guard.BeginDay(Monday.AddDays(7), 1700);
        Assert.Null(guard.Observe(1700));
    }

    [Fact]
    public void DisabledDrawdownStillRequiresAValidFraction()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new LossLimitMonitor(2000, 1, 20, 40, 0, drawdownLimitEnabled: false));
    }
}
