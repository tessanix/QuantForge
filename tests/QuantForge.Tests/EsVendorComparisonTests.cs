using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsVendorComparisonTests
{
    private const string Header = "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol";
    private static readonly DateTimeOffset _start = new(2023, 1, 17, 23, 0, 0, TimeSpan.Zero);
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);

    private static Candle Bar(int minutes, decimal close, long volume = 10)
    {
        var start = _start.AddMinutes(minutes);
        return new(_es, start, start.AddMinutes(1), start.AddMinutes(1), 100, 102, 99, close, volume);
    }

    [Fact]
    public void ParseAndCompareMissingAndDifferentBarsOnIntersection()
    {
        string[] csv = [Header,
            "2023-01-17T23:00:00.000000000Z,33,1,123,100.00,102.00,99.00,101.25,12,ESH3",
            "2023-01-17T23:02:00.000000000Z,33,1,123,100.00,102.00,99.00,101.00,10,ESH3"];
        var vendor = EsVendorComparison.ParseDatabento(csv, "ESH3", pricesInPoints: true);
        var report = EsVendorComparison.Compare([Bar(0, 101), Bar(1, 101)], vendor, _start, _start.AddMinutes(3));
        Assert.Equal(2, report.LocalCount);
        Assert.Equal(2, report.VendorCount);
        Assert.Equal(1, report.CommonCount);
        Assert.Equal(1, report.LocalOnlyCount);
        Assert.Equal(1, report.VendorOnlyCount);
        Assert.Equal(1, report.DifferentMinutes);
        Assert.Equal(1, report.DifferentFields["close"]);
        Assert.Equal(0.25m, report.MaximumAbsoluteDifference["close"]);
        Assert.Equal(2m, report.MaximumAbsoluteDifference["volume"]);
        Assert.Equal(2, report.Examples.Count);
    }

    [Fact]
    public void RejectsWrongSymbolUnclearPriceScaleAndDuplicateMinutes()
    {
        var row = "2023-01-17T23:00:00Z,33,1,123,100,102,99,101,10,ESH3";
        Assert.Throws<FormatException>(() => EsVendorComparison.ParseDatabento([Header, row], "ESM3", true).ToArray());
        Assert.Throws<ArgumentException>(() => EsVendorComparison.ParseDatabento([Header, row], "ESH3", false).ToArray());
        Assert.Throws<FormatException>(() => EsVendorComparison.ParseDatabento([Header, row, row], "ESH3", true).ToArray());
        Assert.Throws<FormatException>(() => EsVendorComparison.ParseDatabento([Header, row.Replace(",33,", ",32,")], "ESH3", true).ToArray());
    }

    [Theory]
    [InlineData("2023-01-17T18:00:00-05:00")]
    [InlineData("2023-01-17T23:00:30Z")]
    [InlineData("2023-01-17T23:00:00.000000001Z")]
    public void RejectsNonUtcOrOffMinuteTimestamps(string timestamp)
    {
        var row = $"{timestamp},33,1,123,100,102,99,101,10,ESH3";
        Assert.Throws<FormatException>(() => EsVendorComparison.ParseDatabento([Header, row], "ESH3", true).ToArray());
    }

    [Fact]
    public void EndBoundaryIsExclusiveAndLocalDuplicatesAreRejected()
    {
        var report = EsVendorComparison.Compare([Bar(0, 101), Bar(1, 101)], [Bar(0, 101), Bar(1, 101)],
            _start, _start.AddMinutes(1));
        Assert.Equal(1, report.CommonCount);
        Assert.Throws<ArgumentException>(() => EsVendorComparison.Compare([Bar(0, 101), Bar(0, 101)], [],
            _start, _start.AddMinutes(1)));
    }

    [Fact]
    public void NoOverlapCannotBePresentedAsAValidComparison()
    {
        Assert.Throws<InvalidDataException>(() => EsVendorComparison.Compare([Bar(0, 101)], [Bar(1, 101)],
            _start, _start.AddMinutes(2)));
    }
}
