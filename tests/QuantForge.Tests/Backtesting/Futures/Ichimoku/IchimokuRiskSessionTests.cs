using QuantForge.Backtesting;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuRiskSessionTests
{
    [Fact]
    public void SessionSnapshotsUseLastReceivedCloseAndLiquidationDate()
    {
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var start = new DateTimeOffset(2024, 1, 7, 23, 58, 0, TimeSpan.Zero);
        Candle Bar(DateTimeOffset t) => new(es, t, t.AddMinutes(1), t.AddMinutes(1), 100, 101, 99, 100, 1);
        var first = Bar(start);
        var second = Bar(start.AddMinutes(1));
        var third = Bar(start.AddDays(1));
        var data = new[]
        {
            new IchimokuReplayMinute(first, null, start.AddDays(1)),
            new IchimokuReplayMinute(second, null, start.AddDays(1)),
            new IchimokuReplayMinute(third, null, start.AddDays(2), ScheduledBreak: true)
        };
        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc,
            RiskLimits: new IchimokuRiskLimits(10, 20, 0.05m));
        var report = IchimokuReplay.Run(data, options);
        Assert.Equal(2, report.RiskSessions.Count);
        Assert.Equal(new DateOnly(2024, 1, 8), report.RiskSessions[0].SessionDate);
        Assert.Equal(second.AvailableAtUtc, report.RiskSessions[0].LastAvailableAtUtc);
        Assert.Equal(100m, report.RiskSessions[0].LastClose);
        Assert.Equal(50000m, report.RiskSessions[0].EquityUsd);
        Assert.Equal(third.AvailableAtUtc, report.RiskSessions[1].LastAvailableAtUtc);
    }
}
