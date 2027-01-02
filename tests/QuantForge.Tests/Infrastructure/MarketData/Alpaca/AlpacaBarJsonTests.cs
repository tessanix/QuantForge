using System.Text.Json;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class AlpacaBarJsonTests
{
    [Fact]
    public void WritesOneMinutePerLineWithoutChangingValues()
    {
        var first = new AlpacaBar(DateTimeOffset.UnixEpoch, 1.1234m, 2, 1, 1.5m, 123);
        AlpacaBar[] bars = [first, first with { StartUtc = first.StartUtc.AddMinutes(1) }];
        var json = AlpacaBarJson.Format(bars);
        Assert.Equal(2, json.Split('\n').Length);
        Assert.Equal(bars, JsonSerializer.Deserialize<AlpacaBar[]>(json));
        Assert.Equal("[]", AlpacaBarJson.Format([]));
    }
}
