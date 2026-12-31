using System.Globalization;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class BacktestCandleCsvTests
{
    private const string Header = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume";
    private const string First = "2023-01-03T14:30:00Z,2023-01-03T14:31:00Z,2023-01-03T14:31:01Z,100.25,101,99.5,100,10";
    private const string Second = "2023-01-03T14:33:00Z,2023-01-03T14:34:00Z,2023-01-03T14:34:00Z,100,102,99,101,0";
    private static readonly Instrument _stock = new("AAPL", "NASDAQ", "USD", 0.01m);
    private static readonly Instrument _future = new("ESH3", "CME", "USD", 0.25m);

    [Fact]
    public void ReadsBothAssetClassesAndKeepsAvailabilityAndGaps()
    {
        var stock = BacktestCandleCsv.Parse([Header, First, Second], _stock).ToArray();
        var future = BacktestCandleCsv.Parse([Header, First, Second], _future).ToArray();
        Assert.Equal(2, stock.Length);
        Assert.Equal(_stock, stock[0].Instrument);
        Assert.Equal(_future, future[0].Instrument);
        Assert.Equal(new DateTimeOffset(2023, 1, 3, 14, 31, 1, TimeSpan.Zero), stock[0].AvailableAtUtc);
        Assert.Equal(100.25m, stock[0].Open);
        Assert.Equal(0, stock[1].Volume);
        Assert.Equal(TimeSpan.FromMinutes(2), stock[1].OpenTimeUtc - stock[0].CloseTimeUtc);
    }

    [Fact]
    public void RejectsWrongHeadersDuplicatesOverlapAndAvailabilityReordering()
    {
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse(["wrong", First], _stock).ToArray());
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse([Header, First, First], _stock).ToArray());
        var overlap = Second.Replace("14:33:00Z", "14:30:30Z");
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse([Header, First, overlap], _stock).ToArray());
        var late = First.Replace("14:31:01Z", "14:35:00Z");
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse([Header, late, Second], _stock).ToArray());
    }

    [Theory]
    [InlineData("2023-01-03T14:30:00+00:00")]
    [InlineData("2023-01-03T09:30:00-05:00")]
    [InlineData("2023-01-03T14:30:00.000000001Z")]
    [InlineData("2023-02-30T14:30:00Z")]
    public void RejectsTimestampsOutsideTheUtcContract(string timestamp)
    {
        var row = First.Replace("2023-01-03T14:30:00Z", timestamp);
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse([Header, row], _stock).ToArray());
    }

    [Theory]
    [InlineData("100.25,101,99.5,100,10", "100.25,101,99.5,100,-1")]
    [InlineData("100.25,101,99.5,100,10", "100.25,101,99.5,100,9223372036854775808")]
    [InlineData("100.25,101,99.5,100,10", "100.25,100,99.5,100,10")]
    [InlineData("100.25,101,99.5,100,10", "100.25,101,100.5,100,10")]
    [InlineData("100.25,101,99.5,100,10", "100.25,101,0,100,10")]
    [InlineData("100.25,101,99.5,100,10", "1e2,101,99.5,100,10")]
    [InlineData("14:31:01Z", "14:30:59Z")]
    [InlineData("14:31:00Z", "14:30:00Z")]
    public void RejectsInvalidBars(string original, string replacement)
    {
        var row = First.Replace(original, replacement);
        Assert.Throws<FormatException>(() => BacktestCandleCsv.Parse([Header, row], _stock).ToArray());
    }

    [Fact]
    public void AcceptsUtcFractionalSecondsWithoutRounding()
    {
        var row = First.Replace("14:31:01Z", "14:31:01.1234567Z");
        var bar = Assert.Single(BacktestCandleCsv.Parse([Header, row], _stock));
        var expected = new DateTimeOffset(2023, 1, 3, 14, 31, 1, TimeSpan.Zero).AddTicks(1234567);
        Assert.Equal(expected, bar.AvailableAtUtc);
    }

    [Fact]
    public void DoesNotDependOnCurrentCultureAndStreamsOnlyWhenEnumerated()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var rowsRead = 0;
            IEnumerable<string> Lines()
            {
                rowsRead++;
                yield return Header;
                rowsRead++;
                yield return First;
                throw new InvalidOperationException("Lecture anticipée");
            }
            var rows = BacktestCandleCsv.Parse(Lines(), _stock);
            Assert.Equal(0, rowsRead);
            Assert.Equal(100.25m, rows.First().Open);
            Assert.Equal(2, rowsRead);
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
