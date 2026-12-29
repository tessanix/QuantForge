using QuantForge.Core;
using Xunit;

namespace QuantForge.Tests;

public class LossGuardTests
{
    private static readonly DateOnly Monday = new(2025, 12, 29);
    private readonly LossLimitMonitor guard = new(2000m, 1.1m, 20m, 40m, 0.05m);

    [Fact]
    public void DailyLockSurvivesRecoveryAndDuplicateSessionUntilNextDay()
    {
        guard.BeginDay(Monday, 2000);
        Assert.Null(guard.Observe(1978.01m));
        Assert.Equal("DailyLossLimit", guard.Observe(1978));
        guard.BeginDay(Monday, 2000);
        Assert.Equal("DailyLossLimit", guard.Observe(2000));
        guard.BeginDay(Monday.AddDays(1), 2000);
        Assert.Null(guard.Observe(2000));
    }

    [Fact]
    public void WeeklyLockSurvivesNewYearWithinIsoWeek()
    {
        guard.BeginDay(Monday, 2000);
        guard.BeginDay(Monday.AddDays(1), 1978);
        Assert.Null(guard.Observe(1956.01m));
        Assert.Equal("WeeklyLossLimit", guard.Observe(1956));
        guard.BeginDay(new DateOnly(2026, 1, 2), 2000);
        Assert.Equal("WeeklyLossLimit", guard.Observe(2000));
        guard.BeginDay(Monday.AddDays(7), 2000);
        Assert.Null(guard.Observe(2000));
    }

    [Fact]
    public void DrawdownUsesIntradayPeakAndRemainsLockedAfterRecovery()
    {
        guard.BeginDay(Monday, 2000);
        guard.Observe(2200);
        guard.BeginDay(Monday.AddDays(7), 2090);
        Assert.Equal("DrawdownLimit", guard.Observe(2200));
        guard.BeginDay(Monday.AddDays(14), 2300);
        Assert.Equal("DrawdownLimit", guard.Observe(2300));
    }

    [Fact]
    public void RequiresOrderedSessionsAndValidThresholds()
    {
        Assert.Throws<InvalidOperationException>(() => guard.Observe(2000));
        guard.BeginDay(Monday, 2000);
        Assert.Throws<ArgumentException>(() => guard.BeginDay(Monday.AddDays(-1), 2000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LossLimitMonitor(2000, 1, 20, 40, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LossLimitMonitor(2000, 0, 20, 40, 0.05m));
    }
}
