using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuReplayTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly IchimokuReplayOptions _options = new(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);

    internal static IEnumerable<IchimokuReplayMinute> Minutes(bool closePosition)
    {
        var start = _signalAt.AddMinutes(-78 * 15);
        var prior = new Candle(_es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        IchimokuReplayMinute Frame(
            DateTimeOffset t,
            decimal open,
            decimal high,
            decimal low,
            decimal close
        ) {
            var bar = new Candle(_es, t, t.AddMinutes(1), t.AddMinutes(1), open, high, low, close, 1);
            return new(bar, prior, _signalAt.AddHours(1));
        }
        for (var t = start; t < _signalAt; t = t.AddMinutes(1))
            yield return Frame(t, 100, 100.25m, 99.75m, 100);
        yield return Frame(_signalAt, 100, 101, 100, 101);
        yield return Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101);
        if (closePosition)
            yield return Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.5m);
    }

    [Fact]
    public void FullSignalToClosedTradeReconcilesUsd()
    {
        var report = IchimokuReplay.Run(Minutes(true), _options);
        var trade = Assert.Single(report.Trades);
        Assert.Equal("MES", trade.Contract);
        Assert.Equal(1, trade.Quantity);
        Assert.Equal(100.75m, trade.EntryPrice);
        Assert.Equal(108.5m, trade.ExitPrice);
        Assert.Equal(37.75m, trade.NetUsd);
        Assert.Equal(50037.75m, report.BalanceUsd);
        Assert.Equal(report.BalanceUsd, report.EquityUsd);
        Assert.False(report.HasOpenPosition);
        Assert.Null(report.FinalReservation);
    }

    [Fact]
    public void OpenPositionRemainsExplicitWithLatentEquity()
    {
        var report = IchimokuReplay.Run(Minutes(false), _options);
        Assert.Empty(report.Trades);
        Assert.True(report.HasOpenPosition);
        Assert.NotNull(report.FinalReservation);
        Assert.Equal(50000, report.BalanceUsd);
        Assert.Equal(50000.25m, report.EquityUsd);
    }

    [Fact]
    public void RefusalRecordsDecisionWithoutExecuting()
    {
        var report = IchimokuReplay.Run(Minutes(true), _options with { RiskBudgetUsd = 0 });
        Assert.Empty(report.Trades);
        Assert.Contains(report.Decisions, decision => decision.Size.Refusal == "InsufficientRiskBudget");
        Assert.Equal(50000, report.BalanceUsd);
    }
}
