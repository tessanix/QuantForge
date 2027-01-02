using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class AmbiguityTraceTests
{
    [Fact]
    public void FullReplayExposesTheAmbiguousMinuteAndChangesStressOutcome()
    {
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var signalAt = new DateTimeOffset(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
        var start = signalAt.AddMinutes(-1170);
        var prior = new Candle(es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        var liquidation = signalAt.AddHours(1);
        IEnumerable<IchimokuReplayMinute> Bars()
        {
            for (var t = start; t < signalAt; t = t.AddMinutes(1))
                yield return Frame(t, 100, 100.25m, 99.75m, 100);
            yield return Frame(signalAt, 100, 101, 100, 101);
            yield return Frame(signalAt.AddMinutes(1), 101, 109, 90, 100);
        }
        IchimokuReplayMinute Frame(DateTimeOffset t, decimal open, decimal high, decimal low, decimal close) =>
            new(new Candle(es, t, t.AddMinutes(1), t.AddMinutes(1), open, high, low, close, 1), prior, liquidation);

        var options = new IchimokuReplayOptions(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
        var baseline = IchimokuReplay.Run(Bars(), options, exploratory: true);
        var stressed = IchimokuReplay.Run(Bars(), options with { StressAmbiguity = true }, exploratory: true);
        var trace = Assert.Single(stressed.Ambiguities);
        Assert.Equal(signalAt.AddMinutes(1), trace.BarStartUtc);
        Assert.Equal("EntryAndProtection", trace.Reason);
        Assert.Equal(stressed.AmbiguousMinutes, stressed.Ambiguities.Count);
        Assert.True(stressed.BalanceUsd < baseline.BalanceUsd);
        Assert.Equal("AmbiguousStress", stressed.Events.Last().Execution.Reason);
    }

    [Theory]
    [InlineData(true, 94)]
    [InlineData(false, 106)]
    public void StressClosesAtAdverseExtremeAndRecordsReason(bool isLong, int expected)
    {
        var start = DateTimeOffset.UnixEpoch;
        var engine = new IchimokuFuturesExecution(conservativeIntrabar: true, stressAmbiguity: true);
        engine.Submit(new IchimokuSignal(isLong, 100, isLong ? 95 : 105, isLong ? 105 : 95, 1),
            start, start.AddMinutes(10), start.AddHours(1));
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var bar = new Candle(es, start, start.AddMinutes(1), start.AddMinutes(1), 100, 106, 94, 100, 1);
        var result = engine.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("AmbiguousStress", result?.Reason);
        Assert.Equal((decimal)expected, result?.Price);
        Assert.Equal("EntryAndProtection", engine.AmbiguityReason);
        Assert.Equal(1, engine.AmbiguousMinutes);
        Assert.Equal(100m, engine.SameBarEntryPrice);
    }

    [Fact]
    public void AmbiguityIsRecordedWhenOrderRemainsOpen()
    {
        var start = DateTimeOffset.UnixEpoch;
        var engine = new IchimokuFuturesExecution(conservativeIntrabar: true);
        engine.Submit(new IchimokuSignal(true, 100, 95, 105, 1),
            start, start.AddMinutes(10), start.AddHours(1));
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var bar = new Candle(es, start, start.AddMinutes(1), start.AddMinutes(1), 101, 105, 99, 100, 1);
        var result = engine.Observe(bar, bar.AvailableAtUtc, 101, 100, null);
        Assert.Equal("Filled", result?.Kind);
        Assert.Equal("EntryAndProtection", engine.AmbiguityReason);
        Assert.Equal(1, engine.AmbiguousMinutes);
    }
}
