using Xunit;

namespace QuantForge.Tests;

public sealed class FuturesRollScheduleTests
{
    private static readonly DateTimeOffset _start = new(2023, 3, 1, 0, 0, 0, TimeSpan.Zero);

    private static FuturesRollSchedule Schedule() => new([
        new("ESH23", _start, _start.AddMinutes(2), _start.AddDays(-1)),
        new("ESM23", _start.AddMinutes(2), _start.AddMinutes(4), _start)
    ]);

    [Fact]
    public void RollRequiresNoCommitmentAndCanBeRetried()
    {
        var schedule = Schedule();
        Assert.False(schedule.Advance(_start, false));
        Assert.False(schedule.Advance(_start.AddMinutes(1), true));
        Assert.Throws<InvalidOperationException>(() => schedule.Advance(_start.AddMinutes(2), true));
        Assert.Equal("ESH23", schedule.ContractId);
        Assert.True(schedule.Advance(_start.AddMinutes(2), false));
        Assert.Equal("ESM23", schedule.ContractId);
        Assert.False(schedule.Advance(_start.AddMinutes(3), false));
        Assert.Throws<ArgumentException>(() => schedule.Advance(_start.AddMinutes(4), false));
    }

    [Fact]
    public void RefusesFutureKnowledgeAndUncoveredTime()
    {
        Assert.Throws<ArgumentException>(() => new FuturesRollSchedule([
            new("ESH23", _start, _start.AddMinutes(2), _start.AddMinutes(1))
        ]));
        Assert.Throws<ArgumentException>(() => new FuturesRollSchedule([
            new("ESH23", _start, _start.AddMinutes(2), _start),
            new("ESM23", _start.AddMinutes(3), _start.AddMinutes(4), _start)
        ]));
        var schedule = Schedule();
        Assert.Throws<ArgumentException>(() => schedule.Advance(_start.AddMinutes(-1), false));
        Assert.False(schedule.Advance(_start, false));
        Assert.Throws<ArgumentException>(() => schedule.Advance(_start, false));
    }
}
