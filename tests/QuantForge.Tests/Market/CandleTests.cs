using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests.Market;

public sealed class CandleTests
{
    private static readonly Instrument Stock = new("XYZ", "XNAS", "USD", 0.01m);
    private static readonly DateTimeOffset Start = new(2026, 1, 2, 9, 30, 0, TimeSpan.FromHours(-5));
    private static readonly DateTimeOffset End = Start.AddMinutes(5);

    [Fact]
    public void InstrumentNormalizesIdentifiers()
    {
        Assert.Equal(Stock, new Instrument(" xyz ", "xnas", "usd", 0.01m));
    }

    [Theory]
    [InlineData("", "XNAS", "USD", 1)]
    [InlineData("XYZ", " ", "USD", 1)]
    [InlineData("XYZ", "XNAS", "U1D", 1)]
    [InlineData("XYZ", "XNAS", "US", 1)]
    [InlineData("XYZ", "XNAS", "USD", 0)]
    public void RejectsInvalidInstrument(string symbol, string exchange, string currency, int tick)
    {
        Assert.ThrowsAny<ArgumentException>(() => new Instrument(symbol, exchange, currency, tick));
    }

    [Fact]
    public void LateBarIsVisibleOnlyWhenReceived()
    {
        var received = End.AddSeconds(3);
        var candle = new Candle(Stock, Start, End, received, 10, 12, 9, 11, 3_000_000_000L);
        Assert.Equal(TimeSpan.Zero, candle.OpenTimeUtc.Offset);
        Assert.Equal(14, candle.OpenTimeUtc.Hour);
        Assert.Equal(TimeSpan.Zero, candle.CloseTimeUtc.Offset);
        Assert.Equal(TimeSpan.Zero, candle.AvailableAtUtc.Offset);
        Assert.False(candle.IsAvailableAt(End));
        Assert.False(candle.IsAvailableAt(received.AddTicks(-1)));
        Assert.True(candle.IsAvailableAt(received));
        Assert.Equal(3_000_000_000L, candle.Volume);
    }

    [Fact]
    public void FlatBarMayHaveZeroVolume()
    {
        Assert.True(new Candle(Stock, Start, End, End, 10, 10, 10, 10, 0).IsAvailableAt(End));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(5, 4)]
    public void RejectsInvalidTimes(int closeMinute, int availableMinute)
    {
        Assert.Throws<ArgumentException>(() => new Candle(Stock, Start, Start.AddMinutes(closeMinute),
            Start.AddMinutes(availableMinute), 10, 12, 9, 11, 1));
    }

    [Theory]
    [InlineData(10, 9, 8, 8, 1)]
    [InlineData(10, 12, 9, 13, 1)]
    [InlineData(8, 12, 9, 11, 1)]
    [InlineData(10, 12, 9, 8, 1)]
    [InlineData(10, 12, 0, 11, 1)]
    [InlineData(10, 12, 9, 11, -1)]
    public void RejectsInvalidBar(int open, int high, int low, int close, long volume)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new Candle(Stock, Start, End, End, open, high, low, close, volume));
    }

    [Fact]
    public void ComparesInstantsAcrossOffsets()
    {
        var candle = new Candle(Stock, Start, End, End.ToUniversalTime(), 1, 1, 1, 1, 0);
        Assert.True(candle.IsAvailableAt(End.ToOffset(TimeSpan.FromHours(1))));
        Assert.Throws<ArgumentNullException>(() => new Candle(null!, Start, End, End, 1, 1, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Instrument("ABC", "XNYS", "USD", -0.01m));
    }
}