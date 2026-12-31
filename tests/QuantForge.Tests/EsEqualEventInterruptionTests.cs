using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsEqualEventInterruptionTests
{
    private static readonly DateTimeOffset _minute = new(2022, 6, 10, 12, 30, 0, TimeSpan.Zero);
    private static readonly EsInterruptionStatus _openingIndication = new("2022-06-10T12:28:00.000000000Z", "2022-06-10T12:28:00.000000001Z", "6", "1", "Y");
    private static readonly EsInterruptionStatus _opening = new("2022-06-10T12:28:00.000000000Z", "2022-06-10T12:28:00.000000002Z", "7", "1", "Y");
    private static readonly EsInterruptionStatus _snapshot = new("2022-06-10T12:28:00.000000000Z", "2022-06-10T12:29:00.000000000Z", "7", "1", "Y");
    private static readonly EsInterruptionStatus _halt = new("2022-06-10T12:30:01.897263831Z", "2022-06-10T12:30:01.905959048Z", "1", "3", "N");
    private static readonly EsInterruptionStatus _indication = new("2022-06-10T12:30:06.897000000Z", "2022-06-10T12:30:06.922872300Z", "6", "3", "Y");
    private static readonly EsInterruptionStatus _resume = new("2022-06-10T12:30:06.897000000Z", "2022-06-10T12:30:06.924462882Z", "7", "3", "Y");

    private static EsReplaySession Session() => new(_minute.AddMinutes(-2), _minute.AddMinutes(3), _minute.AddMinutes(2));
    private static EsResolvedInterruptionProof Verify(params EsInterruptionStatus[] statuses) =>
        EsEqualEventInterruption.Verify(Session(), _minute, _minute.AddMinutes(1), statuses);

    [Fact]
    public void AcceptsOpeningPairSnapshotsAndEqualResumptionWithoutReplacingStrictMode()
    {
        var statuses = new[] { _openingIndication, _opening, _snapshot, _halt, _indication, _resume };
        var proof = Verify(statuses);
        Assert.Equal(_snapshot, proof.PriorStatus);
        Assert.Equal(new[] { _halt, _indication, _resume }, proof.Transitions);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruption.Verify(Session(), _minute, _minute.AddMinutes(1), statuses));
    }

    [Fact]
    public void AcceptsStrictNonEqualTransitionsWithUniquePriorStatus()
    {
        var prior = _snapshot with { EventUtc = "2022-06-10T12:29:00.000000000Z", ReceivedUtc = "2022-06-10T12:29:00.000000001Z" };
        var resume = _resume with { EventUtc = "2022-06-10T12:30:07.000000000Z", ReceivedUtc = "2022-06-10T12:30:07.000000001Z" };
        var strict = EsResolvedInterruption.Verify(Session(), _minute, _minute.AddMinutes(1), [prior, _halt, _indication, resume]);
        var candidate = Verify(prior, _halt, _indication, resume);
        Assert.Equal(strict.MinuteStartUtc, candidate.MinuteStartUtc);
        Assert.Equal(strict.PriorStatus, candidate.PriorStatus);
        Assert.Equal(strict.Transitions, candidate.Transitions);
        Assert.Equal(2, Verify(prior, _halt, resume).Transitions.Count);
    }

    [Fact]
    public void RejectsContradictoryOrUnpairedOpeningSnapshots()
    {
        Assert.Throws<InvalidDataException>(() => Verify(_opening, _snapshot, _halt, _indication, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening with { IsTrading = "N" }, _snapshot, _halt, _indication, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot with { Reason = "3" }, _halt, _indication, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening with { ReceivedUtc = "2022-06-10T12:29:00.000000000Z" }, _halt, _indication, _resume));
    }

    [Fact]
    public void RejectsOlderLaterAndNotYetReceivedPriorEvents()
    {
        var later = _snapshot with { EventUtc = "2022-06-10T12:29:00.000000000Z", ReceivedUtc = "2022-06-10T12:29:00.000000001Z" };
        var stale = _snapshot with { ReceivedUtc = "2022-06-10T12:29:01.000000000Z" };
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, later, stale, _halt, _indication, _resume));
        var notReceived = _snapshot with { ReceivedUtc = "2022-06-10T12:30:00.000000001Z" };
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, notReceived, _halt, _indication, _resume));
        var old = _opening with { EventUtc = "2022-06-10T12:27:59.000000000Z" };
        Assert.Throws<InvalidDataException>(() => Verify(old, _halt, _indication, _resume));
        var futureSnapshot = _snapshot with { ReceivedUtc = "2022-06-10T12:31:00.000000001Z", IsTrading = "N" };
        Assert.Equal(3, Verify(_openingIndication, _opening, _snapshot, _halt, _indication, _resume, futureSnapshot).Transitions.Count);
    }

    [Fact]
    public void RejectsSameTimeAsHaltEqualOrReversedReceiptsAndLateResume()
    {
        var sameHalt = _indication with { EventUtc = _halt.EventUtc };
        var sameResume = _resume with { EventUtc = _halt.EventUtc };
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot, _halt, sameHalt, sameResume));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot, _halt, _indication, _resume with { ReceivedUtc = _indication.ReceivedUtc }));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot, _halt, _resume, _indication));
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot, _halt, _indication, _resume with { ReceivedUtc = "2022-06-10T12:31:00.000000000Z" }));
    }

    [Fact]
    public void RejectsMultipleInterruptionsAndSessionOrPauseBoundaries()
    {
        var again = _halt with { EventUtc = "2022-06-10T12:30:07.000000000Z", ReceivedUtc = "2022-06-10T12:30:07.000000001Z" };
        Assert.Throws<InvalidDataException>(() => Verify(_openingIndication, _opening, _snapshot, _halt, _indication, _resume, again));
        var statuses = new[] { _openingIndication, _opening, _snapshot, _halt, _indication, _resume };
        foreach (var session in new[]
        {
            Session() with { OpenUtc = _minute }, Session() with { CloseUtc = _minute.AddMinutes(1) },
            Session() with { LiquidationBarStartUtc = _minute }, Session() with { MissingBarMinutes = [_minute.AddMinutes(-1)] },
            Session() with { Breaks = [new(_minute.AddMinutes(-1), _minute)] }
        })
            Assert.Throws<InvalidDataException>(() => EsEqualEventInterruption.Verify(session, _minute, _minute.AddMinutes(1), statuses));
    }
}
