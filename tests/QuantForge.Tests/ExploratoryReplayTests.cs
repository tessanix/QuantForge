using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExploratoryReplayTests
{
    [Fact]
    public void MissingExpiryIsExplicitAndNeverInventsAContract()
    {
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var at = new DateTimeOffset(2024, 1, 8, 0, 0, 0, TimeSpan.Zero);
        var previous = new Candle(es, at.AddDays(-1), at, at, 100, 110, 90, 100, 1);
        var series = Enumerable.Range(0, 1173).Select(i =>
        {
            var start = at.AddMinutes(i);
            var signal = i == 1170;
            var candle = new Candle(es, start, start.AddMinutes(1), start.AddMinutes(1),
                100, signal ? 101m : 100.25m, signal ? 100m : 99.75m, signal ? 101m : 100m, 1);
            return new IchimokuReplayMinute(candle, previous, at.AddHours(24));
        });
        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
        var unknown = IchimokuReplay.Run(series, options);
        Assert.Equal("Unknown", unknown.ExpiryStatus);
        Assert.All(unknown.Trades, trade => Assert.Null(trade.ExpiryId));
        var schedule = new FuturesRollSchedule([new("ESH24", at, at.AddDays(1), at.AddDays(-1))]);
        var provided = IchimokuReplay.Run(series, options, schedule);
        Assert.Equal("Provided", provided.ExpiryStatus);
    }
}
