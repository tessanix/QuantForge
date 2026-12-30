using QuantForge.Core.Market;
using Xunit;

namespace HoursStudy.Tests;

public sealed class WindowTests
{
    private static readonly DateTimeOffset _start = new(2023, 3, 13, 13, 0, 0, TimeSpan.Zero);

    private static HistoricalMinuteBar Bar(int minute)
    {
        var time = _start.AddMinutes(minute);
        return new HistoricalMinuteBar("ABC", time, time.AddMinutes(1), time.AddMinutes(1), 100, 103, 99, 102, 120);
    }

    [Fact]
    public void ExcludesOpeningPrintAndLateReports()
    {
        var late = Bar(15) with { AvailableAt = _start.AddMinutes(31), High = 180 };
        var snapshot = HalfHour.Measure("ABC", _start, [Bar(29), late, Bar(0), Bar(-1), Bar(30)]);
        Assert.Equal(2, snapshot.Minutes);
        Assert.Equal(240, snapshot.Volume);
        Assert.Equal(120, snapshot.FirstMinuteVolume);
        Assert.Equal(103, snapshot.High);
        Assert.Equal(200, new Premarket("ABC", new DateOnly(2023, 3, 13), snapshot, 100).ChangeBps);
    }

    [Fact]
    public void NoForwardFillingMissingLastMinute()
    {
        var snapshot = HalfHour.Measure("ABC", _start, [Bar(28)]);
        Assert.Null(snapshot.FinalClose);
        Assert.Equal(0, snapshot.FirstMinuteVolume);
        Assert.Null(new Premarket("ABC", new DateOnly(2023, 3, 13), snapshot, 100).ChangeBps);
        Assert.Null(HalfHour.Measure("ABC", _start, []).Low);
    }

    [Fact]
    public void RejectsDuplicateObservations()
    {
        Assert.Throws<InvalidDataException>(() => HalfHour.Measure("ABC", _start, [Bar(0), Bar(0)]));
    }
}
