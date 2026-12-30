using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace ShortStudy.Tests;

public sealed class SignalTests
{
    private static readonly DateTimeOffset _open = DateTimeOffset.UnixEpoch;
    private static readonly OpeningRangeBreakoutSettings _settings = new(5, 14, 1, 3, 0.1m, 500, 5, 10);

    [Fact]
    public void TriggerDistanceAppliesToBothDirections()
    {
        var settings = _settings with { TriggerTicks = 3 };
        var stats = new OpeningStatistics(100, 1_000_000, 2);
        Assert.False(Candidate.Select(settings, Range(99), stats, [At(6, 98.98m)])!.Hit);
        Assert.True(Candidate.Select(settings, Range(99), stats, [At(6, 98.97m)])!.Hit);
        Assert.False(Candidate.Select(settings, Range(101), stats, [At(6, 101.02m)])!.Hit);
        Assert.True(Candidate.Select(settings, Range(101), stats, [At(6, 101.03m)])!.Hit);
    }

    private static Candle Range(decimal close, long volume = 100) =>
        new(new Instrument("ABC", "XNAS", "USD", 0.01m), _open, _open.AddMinutes(5), _open.AddMinutes(5),
            100, 101, 99, close, volume);

    private static HistoricalMinuteBar At(int minute, decimal price)
    {
        var time = _open.AddMinutes(minute);
        return new HistoricalMinuteBar("ABC", time, time.AddMinutes(1), time.AddMinutes(1), price, price, price, price, 1);
    }

    [Fact]
    public void ShortsRequireBearishRangeAndAllNonDirectionalFilters()
    {
        var stats = new OpeningStatistics(100, 1_000_000, 2);
        Assert.Null(Candidate.Select(_settings, Range(100), stats, []));
        Assert.Null(Candidate.Select(_settings, Range(99, 99), stats, []));
        Assert.Null(Candidate.Select(_settings, Range(99), stats with { AtrUsd = 0.5m }, []));
        Assert.False(Candidate.Select(_settings, Range(101), stats, [At(6, 101.01m)])!.IsShort);
    }

    [Fact]
    public void ShortCrossingIncludesExactTickAndExcludesBothTimeBoundaries()
    {
        var stats = new OpeningStatistics(100, 1_000_000, 2);
        var candidate = Candidate.Select(_settings, Range(99), stats, [At(5, 98), At(6, 98.991m), At(60, 98)]);
        Assert.True(candidate!.IsShort);
        Assert.False(candidate.Hit);
        Assert.Equal(98.99m, candidate.TriggerUsd);
        var first = Candidate.Select(_settings, Range(99), stats, [At(6, 98.99m), At(7, 98)]);
        Assert.Equal(_open.AddMinutes(6), first!.FirstHitUtc);
    }

    [Fact]
    public void RankIgnoresFutureBreakoutsAndResolvesTiesBySymbol()
    {
        var hit = new Candidate("ZZZ", false, 1, 100, _open.AddMinutes(6));
        var noHit = new Candidate("AAA", true, 1, 99, null);
        Assert.Equal(noHit, Assert.Single(Candidate.Rank([hit, noHit], 1)));
        Assert.Equal(hit, Assert.Single(Candidate.Rank([hit, noHit with { RelativeVolume = 0.9m }], 1)));
    }
}
