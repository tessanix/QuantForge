using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctFiveMinuteAggregatorTests
{
    private static readonly Instrument _es = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 3, 13, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EmitsOnlyAfterFiveClosedReceivedMinutesAndPreservesAvailability()
    {
        var aggregation = new IctFiveMinuteAggregator();
        for (var i = 0; i < 4; i++)
            Assert.Null(aggregation.Observe(Minute(i), _start.AddMinutes(i + 1)));
        var last = Minute(4, _start.AddMinutes(6));
        Assert.Throws<ArgumentException>(() => aggregation.Observe(last, _start.AddMinutes(5)));
        var bar = Assert.IsType<Candle>(aggregation.Observe(last, _start.AddMinutes(6)));
        Assert.Equal(_start, bar.OpenTimeUtc);
        Assert.Equal(_start.AddMinutes(5), bar.CloseTimeUtc);
        Assert.Equal(_start.AddMinutes(6), bar.AvailableAtUtc);
        Assert.Equal(100m, bar.Open);
        Assert.Equal(105m, bar.High);
        Assert.Equal(99m, bar.Low);
        Assert.Equal(104m, bar.Close);
        Assert.Equal(50, bar.Volume);
    }

    [Fact]
    public void StartingInsideBlockDoesNotCreateAnIncompleteFiveMinuteCandle()
    {
        var aggregation = new IctFiveMinuteAggregator();
        for (var i = 2; i < 9; i++)
            Assert.Null(aggregation.Observe(Minute(i), _start.AddMinutes(i + 1)));
        var result = Assert.IsType<Candle>(aggregation.Observe(Minute(9), _start.AddMinutes(10)));
        Assert.Equal(_start.AddMinutes(5), result.OpenTimeUtc);
        Assert.Equal(_start.AddMinutes(10), result.CloseTimeUtc);
    }

    [Fact]
    public void RejectsGapDuplicateFutureAndDifferentInstrument()
    {
        var aggregation = new IctFiveMinuteAggregator();
        aggregation.Observe(Minute(0), _start.AddMinutes(1));
        Assert.Throws<ArgumentException>(() => aggregation.Observe(Minute(2), _start.AddMinutes(3)));
        Assert.Throws<ArgumentException>(() => aggregation.Observe(Minute(0), _start.AddMinutes(1)));
        Assert.Throws<ArgumentException>(() => aggregation.Observe(Minute(1), _start.AddMinutes(1)));
        var offTick = new Candle(_es, _start.AddMinutes(1), _start.AddMinutes(2), _start.AddMinutes(2),
            100.1m, 101, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => aggregation.Observe(offTick, _start.AddMinutes(2)));
        var other = new Candle(new Instrument("NQ", "XCME", "USD", 0.25m), _start.AddMinutes(1),
            _start.AddMinutes(2), _start.AddMinutes(2), 100, 101, 99, 100, 1);
        Assert.Throws<ArgumentException>(() => aggregation.Observe(other, _start.AddMinutes(2)));
        Assert.Null(aggregation.Observe(Minute(1), _start.AddMinutes(2)));
    }

    private static Candle Minute(int offset, DateTimeOffset? availableAt = null)
    {
        var open = _start.AddMinutes(offset);
        return new Candle(_es, open, open.AddMinutes(1), availableAt ?? open.AddMinutes(1),
            100 + offset, 101 + offset, 99 + offset, 100 + offset, 10);
    }
}
