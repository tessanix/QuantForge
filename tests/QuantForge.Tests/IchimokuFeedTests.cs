using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuFeedTests
{
    private const string Header = "datetime;open;high;low;close;volume";
    private const string Row = "2024-01-08T16:30:00.0;100;101;100;101;10";

    [Fact]
    public void TimestampConventionIsExplicitAndDuplicatesFail()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-5), "Test", "Test");
        var bar = EsMinuteCsv.Parse([Header, Row], zone, timestampIsEnd: true).Single();
        Assert.Equal(new DateTimeOffset(2024, 1, 8, 21, 30, 0, TimeSpan.Zero), bar.AvailableAtUtc);
        Assert.Equal(bar.AvailableAtUtc.AddMinutes(-1), bar.OpenTimeUtc);
        Assert.Throws<FormatException>(() => EsMinuteCsv.Parse([Header, Row, Row], zone, false).ToArray());
    }

    [Fact]
    public void OnlyCompletedCloudsAndReceivedMinutesCanTriggerAnEntry()
    {
        var signalBar = EsMinuteCsv.Parse([Header, Row], TimeZoneInfo.Utc, false).Single();
        var indicators = new IchimokuIndicators(TimeZoneInfo.Utc);
        var start = signalBar.OpenTimeUtc.AddMinutes(-78 * 15);
        var prior = new Candle(signalBar.Instrument, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        for (var t = start; t < signalBar.OpenTimeUtc; t = t.AddMinutes(1))
        {
            var end = t.AddMinutes(1);
            var bar = new Candle(signalBar.Instrument, t, end, end, 100, 100.25m, 99.75m, 100, 1);
            Assert.Null(indicators.Observe(bar, prior, end));
        }

        Assert.Throws<ArgumentException>(() => indicators.Observe(signalBar, prior, signalBar.OpenTimeUtc));
        var now = signalBar.AvailableAtUtc;
        var snapshot = indicators.Observe(signalBar, prior, now)!;
        Assert.Equal(100m, snapshot.SpanB15);
        Assert.Equal(new IchimokuSignal(true, 100.75m, 91m, 108.5m, 1), IchimokuEntry.Evaluate(snapshot, now));

        var next = now.AddMinutes(1);
        var gap = new Candle(signalBar.Instrument, next, next.AddMinutes(1), next.AddMinutes(1),
            109, 110, 108, 109, 10);
        Assert.Throws<ArgumentException>(() => indicators.Observe(gap, prior, gap.AvailableAtUtc));
        var after = indicators.Observe(gap, prior, gap.AvailableAtUtc, scheduledBreak: true)!;
        Assert.Equal((12 * 0.5m + 1 + 9) / 14, after.Atr);
    }
}
