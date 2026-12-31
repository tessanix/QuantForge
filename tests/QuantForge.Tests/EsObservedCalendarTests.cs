using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsObservedCalendarTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 2, 22, 0, 0, TimeSpan.Zero);

    private static Candle Minute(DateTimeOffset start, decimal price) =>
        new(_es, start, start.AddMinutes(1), start.AddMinutes(1), price, price, price, price, 1);

    [Fact]
    public void UsesOnlyPreviousDayAndMarksMissingMinutes()
    {
        var first = Minute(_start, 100);
        var second = Minute(_start.AddMinutes(2), 101);
        var third = Minute(_start.AddDays(1), 200);
        var frames = EsObservedCalendar.Prepare([first, second, third]).ToArray();
        Assert.Null(frames[0].PriorSession);
        Assert.True(frames[1].ScheduledBreak);
        Assert.NotNull(frames[2].PriorSession);
        Assert.Equal(101m, frames[2].PriorSession!.Close);
        Assert.Equal(_start.AddDays(1), frames[2].PriorSession!.AvailableAtUtc);
        Assert.Equal(_start.AddDays(2).AddMinutes(-80), frames[2].LiquidationBarStartUtc);
    }

    [Fact]
    public void RejectsDuplicateAndOutOfOrderBars()
    {
        var first = Minute(_start, 100);
        Assert.Throws<InvalidDataException>(() => EsObservedCalendar.Prepare([first, first]).ToArray());
    }
}
