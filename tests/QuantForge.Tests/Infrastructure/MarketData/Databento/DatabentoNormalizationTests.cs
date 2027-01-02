using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class DatabentoNormalizationTests : IDisposable
{
    private const string Header = "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol\n";
    private const string Bar = "2023-01-03T10:00:00.000000000Z,33,1,123,100.00,101.00,99.25,100.50,42,ESH3\n";
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 10, 0, 0, TimeSpan.Zero);
    private readonly TemporaryWorkspace _workspace = new("qf-normalize-");

    public void Dispose() => _workspace.Dispose();

    private DatabentoPartition Normalize(string rows)
    {
        var path = _workspace.PathFor("ESH3.csv");
        File.WriteAllText(path, Header + rows);
        return DatabentoNormalization.ConvertPartition(path, "ESH3", _start, _start.AddMinutes(3));
    }

    [Fact]
    public void KeepsSourcePrecisionAndGapsAndUsesCloseAsAssumedAvailability()
    {
        var rows = Bar + Bar.Replace("10:00:", "10:02:");
        var result = Normalize(rows);
        var expected = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume\r\n" +
            "2023-01-03T10:00:00Z,2023-01-03T10:01:00Z,2023-01-03T10:01:00Z,100.00,101.00,99.25,100.50,42\r\n" +
            "2023-01-03T10:02:00Z,2023-01-03T10:03:00Z,2023-01-03T10:03:00Z,100.00,101.00,99.25,100.50,42\r\n";
        Assert.Equal(expected, Encoding.UTF8.GetString(result.Bars));
        Assert.Equal(2, result.RowCount);
        Assert.Equal("123", result.InstrumentId);
        var manifest = JsonElement.Parse(result.Manifest);
        Assert.Equal("bar_close_assumed_not_vendor_verified", manifest.GetProperty("availabilityAssumption").GetString());
        Assert.Equal(Hash(Header + rows), manifest.GetProperty("sourceSha256").GetString());
        Assert.Equal(Hash(expected), manifest.GetProperty("normalizedSha256").GetString());
        Assert.EndsWith("}\r\n", Encoding.UTF8.GetString(result.Manifest));
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Theory]
    [InlineData("10:00:", "09:59:")]
    [InlineData("10:00:", "10:03:")]
    [InlineData("10:00:00", "10:00:01")]
    [InlineData("000000000Z", "000000001Z")]
    [InlineData("ESH3", "ESM3")]
    [InlineData("33,1,", "33,2,")]
    [InlineData("33,1,", "18,1,")]
    [InlineData("100.50", "100.51")]
    [InlineData("99.25", "100.25")]
    [InlineData("101.00", "100.25")]
    [InlineData("42", "-1")]
    [InlineData("42", "9223372036854775808")]
    public void RejectsMalformedBars(string original, string replacement) =>
        Assert.Throws<InvalidDataException>(() => Normalize(Bar.Replace(original, replacement)));

    [Fact]
    public void RejectsEmptyDuplicateAndMixedInstrumentPartitions()
    {
        Assert.Throws<InvalidDataException>(() => Normalize(""));
        Assert.Throws<InvalidDataException>(() => Normalize(Bar + Bar));
        var other = Bar.Replace("10:00:", "10:01:").Replace("123,", "124,");
        Assert.Throws<InvalidDataException>(() => Normalize(Bar + other));
    }
}
