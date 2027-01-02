using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuRollReplayTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _roll = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _roll.AddMinutes(-1170);
    private static readonly IchimokuReplayOptions _options = new(50000, 0, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);

    private static FuturesRollSchedule Schedule(bool changeContract, DateTimeOffset end) => new(
        changeContract
            ? [new("ESH24", _start, _roll, _start), new("ESM24", _roll, end, _roll)]
            : [new("ESH24", _start, end, _start)]
    );

    private static Candle Session(DateTimeOffset start, DateTimeOffset end) =>
        new(_es, start, end, end, 100, 110, 90, 100, 1);

    private static IEnumerable<IchimokuReplayMinute> Minutes(DateTimeOffset signalAt, Candle? prior)
    {
        for (var at = _start; at <= signalAt; at = at.AddMinutes(1))
        {
            var signal = at == signalAt;
            var bar = new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1),
                100, signal ? 101m : 100.25m, signal ? 100m : 99.75m, signal ? 101m : 100m, 1);
            yield return new(bar, at >= _roll && prior is not null && at >= prior.CloseTimeUtc ? prior : null,
                signalAt.AddHours(1));
        }
    }

    [Fact]
    public void RollResetsPreviouslyWarmIndicatorsEvenWithANewContractPriorSession()
    {
        var signalAt = _roll.AddMinutes(1);
        var newPrior = Session(_roll, signalAt);
        var minutes = Minutes(signalAt, newPrior).ToArray();
        var noChange = IchimokuReplay.Run(minutes, _options, Schedule(false, signalAt.AddMinutes(1)));
        var changed = IchimokuReplay.Run(minutes, _options, Schedule(true, signalAt.AddMinutes(1)));

        Assert.Single(noChange.Decisions);
        Assert.Empty(changed.Decisions);
        Assert.Empty(changed.Trades);
    }

    [Fact]
    public void WarmedNewContractRequiresItsOwnPreviouslyCompletedSession()
    {
        var signalAt = _roll.AddMinutes(1170);
        var oldPrior = Session(_start, _roll);
        var newPrior = Session(_roll, signalAt);
        var end = signalAt.AddMinutes(1);
        var noChange = IchimokuReplay.Run(Minutes(signalAt, oldPrior), _options, Schedule(false, end));
        var stalePrior = IchimokuReplay.Run(Minutes(signalAt, oldPrior), _options, Schedule(true, end));
        var freshPrior = IchimokuReplay.Run(Minutes(signalAt, newPrior), _options, Schedule(true, end));

        Assert.Single(noChange.Decisions);
        Assert.Empty(stalePrior.Decisions);
        var decision = Assert.Single(freshPrior.Decisions);
        Assert.Equal(signalAt.AddMinutes(1), decision.AtUtc);
        Assert.Empty(freshPrior.Trades);
    }
}
