using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctSwingTrendTests
{
    private static readonly Instrument _instrument = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void StrictReversalRequiresMoreThanTheConfiguredThreshold()
    {
        var equal = Enumerable.Range(0, 21).Select(i => Bar(i, 1250m, 1249.75m)).ToArray();
        var crossed = equal.ToArray();
        crossed[20] = Bar(20, 1250m, 1249.50m);
        Assert.Empty(IctSwingTrend.Evaluate(equal, _start.AddHours(2))!.Highs);
        var high = Assert.Single(IctSwingTrend.Evaluate(crossed, _start.AddHours(2))!.Highs);
        Assert.Equal(_start, high.ExtremeStartUtc);
        Assert.Equal(_start.AddMinutes(105), high.ConfirmedAtUtc);
    }

    [Fact]
    public void DetectsTheHistoricalDirectionalTrendWithClosedBars()
    {
        var bars = Example();
        var result = IctSwingTrend.Evaluate(bars, _start.AddHours(2))!;
        Assert.Equal(IctTrend.Bullish, result.Trend);
        Assert.Equal(new[] { 101m, 102m }, result.Highs.Select(s => s.Price));
        Assert.Equal(new[] { 99m, 99.5m }, result.Lows.Select(s => s.Price));
        Assert.Equal(_start.AddMinutes(5), result.Highs[0].ConfirmedAtUtc);
        Assert.Equal(_start.AddMinutes(15), result.Lows[0].ConfirmedAtUtc);
    }

    [Fact]
    public void ConfirmationCannotPrecedeAnyEarlierDelayedObservation()
    {
        var bars = Example();
        bars[0] = Bar(0, 101m, 100m, _start.AddMinutes(20));
        var result = IctSwingTrend.Evaluate(bars, _start.AddHours(2))!;
        Assert.Equal(_start.AddMinutes(20), result.Highs[0].ConfirmedAtUtc);
        Assert.Equal(_start.AddMinutes(20), result.Lows[0].ConfirmedAtUtc);
    }

    [Theory]
    [InlineData(100.5, 98, IctTrend.Bearish)]
    [InlineData(101, 99, IctTrend.Bullish)]
    public void FallingSwingsAreBearishAndEqualSwingsRetainBullishPriority(
        decimal secondHigh,
        decimal secondLow,
        IctTrend expected
    ) {
        var bars = new List<Candle>
        {
            Bar(0, 101, 100), Bar(1, 100, 99), Bar(2, 100, 99),
            Bar(3, secondHigh, 99.5m), Bar(4, secondHigh - 0.25m, secondLow),
            Bar(5, secondLow + 1m, secondLow)
        };
        bars.AddRange(Enumerable.Range(6, 15).Select(i => Bar(i, 110 + i, 109 + i)));
        Assert.Equal(expected, IctSwingTrend.Evaluate(bars, _start.AddHours(2))!.Trend);
    }

    [Fact]
    public void UnreceivedBarReturnsUnavailableAndLaterDataCannotBeUsed()
    {
        var bars = Example();
        Assert.Null(IctSwingTrend.Evaluate(bars, _start.AddMinutes(104)));
        var changed = bars.ToArray();
        changed[20] = Bar(20, 130, 120);
        Assert.Null(IctSwingTrend.Evaluate(changed, _start.AddMinutes(104)));
    }

    [Fact]
    public void OffTickPricesAreRejectedOnlyWhenTheWindowIsAvailable()
    {
        var bars = Example();
        bars[20] = Bar(20, 130.01m, 120m);
        Assert.Null(IctSwingTrend.Evaluate(bars, _start.AddMinutes(104)));
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(bars, _start.AddMinutes(105)));
    }

    [Fact]
    public void RejectsGapsInstrumentsAndIncompleteWindows()
    {
        var bars = Example();
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(bars[..20], _start.AddHours(2)));
        bars[10] = Bar(11, 110, 109);
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(bars, _start.AddHours(2)));
        bars = Example();
        bars[10] = Bar(10, 110, 109, instrument: new Instrument("NQ", "XCME", "USD", 0.25m));
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(bars, _start.AddHours(2)));
    }

    [Fact]
    public void RejectsWrongContractTickAndMisalignedFiveMinuteBars()
    {
        var wrongContract = Enumerable.Range(0, 21)
            .Select(i => Bar(i, 101, 100, instrument: new Instrument("NQ", "XCME", "USD", 0.25m))).ToArray();
        var wrongTick = Enumerable.Range(0, 21)
            .Select(i => Bar(i, 101, 100, instrument: new Instrument("ES", "XCME", "USD", 0.5m))).ToArray();
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(wrongContract, _start.AddHours(2)));
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(wrongTick, _start.AddHours(2)));

        var misaligned = Enumerable.Range(0, 21).Select(i =>
        {
            var start = _start.AddMinutes(i * 5 + 1);
            return new Candle(_instrument, start, start.AddMinutes(5), start.AddMinutes(5), 100, 101, 100, 101, 1);
        }).ToArray();
        Assert.Throws<ArgumentException>(() => IctSwingTrend.Evaluate(misaligned, _start.AddHours(2)));
    }

    [Fact]
    public void NoConfirmedSwingsAreNotAValidDirectionalTrend()
    {
        var bars = Enumerable.Range(0, 21).Select(i => Bar(i, 100m + i, 99.75m + i)).ToArray();
        Assert.Equal(IctTrend.Range, IctSwingTrend.Evaluate(bars, _start.AddHours(2))!.Trend);
    }

    private static Candle[] Example()
    {
        var bars = new List<Candle>
        {
            Bar(0, 101, 100), Bar(1, 100, 99), Bar(2, 100, 99),
            Bar(3, 102, 101), Bar(4, 101, 100), Bar(5, 100, 99.5m), Bar(6, 100.5m, 99.5m)
        };
        bars.AddRange(Enumerable.Range(7, 14).Select(i => Bar(i, 101 + i, 100 + i)));
        return bars.ToArray();
    }

    private static Candle Bar(
        int index,
        decimal high,
        decimal low,
        DateTimeOffset? availableAt = null,
        Instrument? instrument = null
    ) {
        var start = _start.AddMinutes(index * 5);
        return new Candle(instrument ?? _instrument, start, start.AddMinutes(5), availableAt ?? start.AddMinutes(5),
            low, high, low, high, 1);
    }
}
