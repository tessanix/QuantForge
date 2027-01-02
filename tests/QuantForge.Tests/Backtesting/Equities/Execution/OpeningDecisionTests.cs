using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class OpeningDecisionTests
{
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 14, 1, 1, 0.1m, 500, 5, 10);
    private static readonly SyntheticOpeningData _sample = new("AAA", 0.01m, 6, 8, 4, 7,
        1000, 1000, 1_000_000, 0.51m, 0);

    private static List<SessionEvent> Events(params SyntheticOpeningData[] samples)
    {
        var day = new SyntheticDay(new DateOnly(2023, 3, 20), new TimeOnly(16, 0), 5, 14, 2200,
            1.1m, 0.7m, 4, samples, []);
        return EquitySessionReplay.Run(_settings, day).Events;
    }

    [Fact]
    public void ReportsEveryFailedFilterAtTheBoundary()
    {
        var events = Events(_sample with { Open = 5, Close = 5, AtrUsd = 0.50m,
            MeanDailyVolume = 999_999, Volume = 999 });
        var item = Assert.Single(events, e => e.Kind == "Filtered");
        Assert.Equal(["OpeningPriceTooLow", "NonBullishOpening", "InsufficientAtr",
            "InsufficientDailyVolume", "InsufficientRelativeVolume"], item.Reasons);
        Assert.NotNull(item.Indicators);
        Assert.Equal(0.999m, item.Indicators.RelativeVolume);
        Assert.False(item.Indicators.BullishOpening);
    }

    [Fact]
    public void MissingReferenceVolumeDoesNotProduceARatio()
    {
        var item = Assert.Single(Events(_sample with { MeanOpeningVolume = 0 }), e => e.Kind == "Filtered");
        Assert.Equal(["InvalidMeanOpeningVolume"], item.Reasons);
        Assert.NotNull(item.Indicators);
        Assert.Null(item.Indicators.RelativeVolume);
    }

    [Fact]
    public void LateCandleDoesNotExposeFutureIndicators()
    {
        var item = Assert.Single(Events(_sample with { DelaySeconds = 1, Volume = 1 }), e => e.Kind == "Late");
        Assert.Equal(["OpeningUnavailable"], item.Reasons);
        Assert.Null(item.Indicators);
    }

    [Fact]
    public void ThresholdPassesAndRankIsReportedSeparately()
    {
        var events = Events(_sample, _sample with { Symbol = "BBB" });
        var armed = Assert.Single(events, e => e.Kind == "Armed");
        var excluded = Assert.Single(events, e => e.Kind == "RankExcluded");
        Assert.Equal("AAA", armed.Symbol);
        Assert.Equal(1m, armed.Indicators?.RelativeVolume);
        Assert.Equal(armed.Indicators, excluded.Indicators);
        Assert.Equal(["CandidateLimitReached"], excluded.Reasons);
    }
}
