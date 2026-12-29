using TradingBot.Core;
using Xunit;

namespace TradingBot.Tests;

public sealed class SessionClockTests
{
    [Theory]
    [InlineData(3, 6, 14)]
    [InlineData(3, 9, 13)]
    [InlineData(10, 30, 13)]
    [InlineData(11, 2, 14)]
    public void UsesNewYorkDaylightSaving(int month, int day, int hour)
    {
        var clock = new SessionClock(new DateOnly(2026, month, day), new TimeOnly(16, 0));
        Assert.Equal(new DateTimeOffset(2026, month, day, hour, 30, 0, TimeSpan.Zero), clock.OpenUtc);
        Assert.Equal(clock.OpenUtc, clock.NowUtc);
        Assert.Equal(clock.OpenUtc.AddMinutes(390), clock.CloseUtc);
    }

    [Fact]
    public void EarlyCloseIsInclusiveAndCannotBeExceeded()
    {
        var clock = new SessionClock(new DateOnly(2026, 11, 27), new TimeOnly(13, 0));
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 18, 0, 0, TimeSpan.Zero), clock.CloseUtc);
        clock.AdvanceTo(clock.CloseUtc.ToOffset(TimeSpan.FromHours(-5)));
        clock.AdvanceTo(clock.CloseUtc);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.AdvanceTo(clock.CloseUtc.AddTicks(1)));
        Assert.Equal(clock.CloseUtc, clock.NowUtc);
        Assert.Equal(TimeSpan.Zero, clock.NowUtc.Offset);
    }

    [Fact]
    public void RejectsRewindWithoutMutation()
    {
        var clock = new SessionClock(new DateOnly(2026, 3, 9), new TimeOnly(16, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.AdvanceTo(clock.OpenUtc.AddTicks(-1)));
        clock.AdvanceTo(clock.OpenUtc.AddMinutes(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.AdvanceTo(clock.OpenUtc));
        Assert.Equal(clock.OpenUtc.AddMinutes(1), clock.NowUtc);
    }

    [Theory]
    [InlineData(7, 16, 0)]
    [InlineData(8, 16, 0)]
    [InlineData(9, 9, 30)]
    [InlineData(9, 9, 29)]
    [InlineData(9, 16, 1)]
    public void RejectsWeekendAndInvalidClose(int day, int hour, int minute)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SessionClock(new DateOnly(2026, 3, day), new TimeOnly(hour, minute)));
    }
}