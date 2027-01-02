using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExploratoryReplayTests
{
    [Fact]
    public void MissingExpiryIsExplicitAndNeverInventsAContract()
    {
        var minutes = IchimokuReplayTests.Minutes(closePosition: true).ToArray();
        // Le contrat doit déjà être observé à l'ouverture de la séance pivot.
        var at = minutes[0].PriorSession!.OpenTimeUtc;
        var first = new Candle(minutes[0].Bar.Instrument, at, at.AddMinutes(1), at.AddMinutes(1),
            100, 100.25m, 99.75m, 100, 1);
        minutes[0] = minutes[0] with { ScheduledBreak = true };
        var series = minutes.Prepend(new IchimokuReplayMinute(first, null, at.AddHours(1)));
        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
        var unknown = IchimokuReplay.Run(series, options);
        Assert.Equal("Unknown", unknown.ExpiryStatus);
        var trade = Assert.Single(unknown.Trades);
        Assert.Null(trade.ExpiryId);
        var schedule = new FuturesRollSchedule([new("ESH24", at, at.AddDays(2), at.AddDays(-1))]);
        var provided = IchimokuReplay.Run(series, options, schedule);
        Assert.Equal("Provided", provided.ExpiryStatus);
        Assert.Equal(trade with { ExpiryId = "ESH24" }, Assert.Single(provided.Trades));
    }
}
