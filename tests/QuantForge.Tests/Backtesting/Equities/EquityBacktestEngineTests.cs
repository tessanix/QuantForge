using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class EquityBacktestEngineTests
{
    private const string Header = "date,symbol,open,high,low,close,volume,openingVolume,p1,p2,p3,p4,p5";
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 2, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _options = new(500, 1, 0, 0, 20, 40, 0.05m);

    private static BacktestReport Run(OpeningRangeBreakoutSettings settings, BacktestOptions options, HistoryRow[] rows)
    {
        return EquityBacktestEngine.Run(settings, options, rows, DemoCsv.Schedule);
    }

    private static HistoryRow Row(int day)
    {
        return new HistoryRow(new DateOnly(2026, 1, day), "XYZ", 98, 99.99m, 97, 99,
            1_000_000, 1000, [100, 100, 100, 100, 101], 0.01m);
    }

    [Fact]
    public void SettlesAfterWeekendAndReplaysDeterministically()
    {
        HistoryRow[] rows = [Row(7), Row(8), Row(9), Row(12)];
        var report = Run(_settings, _options, rows);
        Assert.Equal(2, report.WarmupDays);
        Assert.Equal(2, report.Sessions.Count);
        var friday = report.Sessions[0];
        var monday = report.Sessions[1];
        Assert.Equal(0m, friday.AvailableCashUsd);
        Assert.Equal(505m, friday.UnsettledUsd);
        Assert.Equal(505m, monday.InitialUsd);
        Assert.Equal(5, Assert.Single(monday.Trades).Shares);
        Assert.Equal(510m, report.FinalUsd);
        var replay = Run(_settings, _options, rows);
        Assert.Equal(report.Sessions.SelectMany(s => s.Events), replay.Sessions.SelectMany(s => s.Events));
    }

    [Fact]
    public void FuturePriceSpikeCannotChangeInitialStopOrQuantity()
    {
        var spike = Row(9) with { Prices = [100, 150, 100, 100, 101] };
        var baseline = Run(_settings, _options, [Row(7), Row(8), Row(9)]);
        var altered = Run(_settings, _options, [Row(7), Row(8), spike]);
        var trade = Assert.Single(altered.Sessions.Single().Trades);
        Assert.Equal(99.60m, trade.StopUsd);
        var original = Assert.Single(baseline.Sessions.Single().Trades);
        Assert.True(trade.MfeUsd > original.MfeUsd);
        Assert.Equal(original with { MfeUsd = trade.MfeUsd }, trade);
    }

    [Fact]
    public void DailyVolumeOnlyChangesNextSessionEligibility()
    {
        var lowVolume = Row(9) with { Volume = 1000 };
        var result = Run(_settings, _options, [Row(7), Row(8), lowVolume, Row(12)]);
        Assert.Single(result.Sessions[0].Trades);
        Assert.Empty(result.Sessions[1].Trades);
    }

    [Theory]
    [InlineData("bad header", "")]
    [InlineData(Header, "2026-01-09,XYZ")]
    public void RejectsMalformedCsv(string header, string line)
    {
        Assert.Throws<ArgumentException>(() => DemoCsv.Parse([header, line]).ToArray());
    }

    [Fact]
    public void RejectsNonChronologicalInput()
    {
        Assert.Throws<ArgumentException>(() => Run(_settings, _options, [Row(8), Row(7), Row(9)]));
    }

    [Fact]
    public void LossLockBlocksNewSignalsButAllowsExit()
    {
        var loss = Row(9) with { Prices = [100, 99, 99, 99, 99] };
        var second = Row(9) with { Symbol = "AAA", Prices = [99, 100, 100, 100, 101] };
        var result = Run(_settings, _options with { InitialUsd = 2000, DailyLossEur = 1 },
            [Row(7), Row(7) with { Symbol = "AAA" }, Row(8), Row(8) with { Symbol = "AAA" }, loss, second]);
        var day = Assert.Single(result.Sessions);
        Assert.Equal("Stop", Assert.Single(day.Trades).Reason);
        Assert.Contains(day.Events, e => e.Kind == "Rejected" && e.Detail == "DailyLossLimit");
        Assert.Equal(0m, day.OpenRiskEur);
    }
}