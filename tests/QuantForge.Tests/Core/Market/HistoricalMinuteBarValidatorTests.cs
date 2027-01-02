using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests.Market;

public sealed class HistoricalMinuteBarValidatorTests
{
    private static readonly DateTimeOffset Open = new(2023, 6, 1, 13, 30, 0, TimeSpan.Zero);

    private static HistoricalMinuteBar Bar(int minute) =>
        new("XYZ", Open.AddMinutes(minute), Open.AddMinutes(minute + 1),
            Open.AddMinutes(minute + 1), 100, 101, 99, 100, 1000);

    [Fact]
    public void CompleteAlignedBarsPass()
    {
        Assert.Empty(HistoricalMinuteBarValidator.Validate("XYZ", Open, Open.AddMinutes(2), [Bar(0), Bar(1)]));
    }

    [Fact]
    public void ReportsDuplicatesMissingAndBadIntervals()
    {
        var issues = HistoricalMinuteBarValidator.Validate("XYZ", Open, Open.AddMinutes(3),
            [Bar(0), Bar(0), Bar(1) with { End = Open.AddMinutes(3) }, Bar(3)]);
        Assert.Single(issues, i => i.Code == "Duplicate");
        Assert.Equal(2, issues.Count(i => i.Code == "InvalidInterval"));
        Assert.Equal(2, issues.Count(i => i.Code == "MissingMinute"));
    }

    [Fact]
    public void ValidatesValuesAndAvailabilityIndependently()
    {
        var bad = Bar(0) with { Low = 102, Volume = -1, AvailableAt = Open.AddSeconds(1) };
        var late = Bar(1) with { AvailableAt = Open.AddMinutes(3) };
        var issues = HistoricalMinuteBarValidator.Validate("XYZ", Open, Open.AddMinutes(2),
            [bad, late], Open.AddMinutes(2));
        Assert.Single(issues, i => i.Code == "InvalidOhlcv");
        Assert.Single(issues, i => i.Code == "InvalidAvailability");
        Assert.Single(issues, i => i.Code == "NotYetAvailable");
    }

    [Fact]
    public void HandlesOffsetsAndDoesNotCountAnotherSymbol()
    {
        var other = Bar(0) with { Symbol = "ABC" };
        var same = Bar(1) with { Start = Open.AddMinutes(1).ToOffset(TimeSpan.FromHours(-4)) };
        var issues = HistoricalMinuteBarValidator.Validate("XYZ", Open, Open.AddMinutes(2), [other, same]);
        Assert.Single(issues, i => i.Code == "UnexpectedSymbol");
        Assert.Single(issues, i => i.Code == "MissingMinute" && i.Start == Open);
    }

    [Fact]
    public void RejectsInvalidSession()
    {
        Assert.Throws<ArgumentException>(() =>
            HistoricalMinuteBarValidator.Validate("XYZ", Open, Open.AddSeconds(61), []));
    }
}
