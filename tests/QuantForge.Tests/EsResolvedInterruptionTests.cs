using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsResolvedInterruptionTests
{
    private static readonly DateTimeOffset _start = new(2022, 6, 10, 12, 30, 0, TimeSpan.Zero);
    private static readonly EsInterruptionStatus _prior = new("2022-06-10T12:29:00.000000000Z", "2022-06-10T12:29:00.000000001Z", "7", "1", "Y");
    private static readonly EsInterruptionStatus _halt = new("2022-06-10T12:30:01.897263831Z", "2022-06-10T12:30:01.905959048Z", "1", "3", "N");
    private static readonly EsInterruptionStatus _prepare = new("2022-06-10T12:30:03.000000000Z", "2022-06-10T12:30:03.000000001Z", "6", "3", "Y");
    private static readonly EsInterruptionStatus _resume = new("2022-06-10T12:30:06.924462881Z", "2022-06-10T12:30:06.924462882Z", "7", "3", "Y");

    private static EsReplaySession Session() => new(_start.AddMinutes(-2), _start.AddMinutes(3), _start.AddMinutes(2));

    private static EsResolvedInterruptionProof Verify(params EsInterruptionStatus[] statuses) =>
        EsResolvedInterruption.Verify(Session(), _start, _start.AddMinutes(1), statuses);

    [Fact]
    public void AcceptsOneFullyReceivedInterruptionAndRetainsNanoseconds()
    {
        var proof = Verify(_prior, _halt, _prepare, _resume);
        Assert.Equal(_prior, proof.PriorStatus);
        Assert.Equal(new[] { _halt, _prepare, _resume }, proof.Transitions);
        Assert.Equal("2022-06-10T12:30:01.897263831Z", proof.Transitions[0].EventUtc);
        Assert.Equal(_start.AddMinutes(1), proof.AvailableAtUtc);
        Assert.Equal(2, Verify(_prior, _halt, _resume).Transitions.Count);
    }

    [Fact]
    public void RequiresTradingBeforeMinuteAndFullResumption()
    {
        Assert.Throws<InvalidDataException>(() => Verify(_halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior with { Action = "6" }, _halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior with { EventUtc = "2022-06-10T12:29:30.000000000Z", ReceivedUtc = "2022-06-10T12:29:30.000000001Z", Action = "1", IsTrading = "N" }, _prior with { ReceivedUtc = "2022-06-10T12:29:31.000000000Z" }, _halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _prepare));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume with { IsTrading = "~" }));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt with { Reason = "1" }, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _prepare with { Action = "8" }, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior with { EventUtc = "2022-06-10T12:27:59.999999999Z" }, _halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior with { EventUtc = "2022-06-10T12:27:59.999999999Z", ReceivedUtc = "2022-06-10T12:28:00.000000001Z" }, _halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _prior with { ReceivedUtc = "2022-06-10T12:29:00.000000002Z", Action = "1", IsTrading = "N" }, _halt, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _prior with { ReceivedUtc = "2022-06-10T12:29:00.000000002Z" }, _halt, _resume));
    }

    [Fact]
    public void RefusesBoundariesLateMessagesAndUncertainEventOrder()
    {
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt with { EventUtc = "2022-06-10T12:30:00.000000000Z" }, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume with { ReceivedUtc = "2022-06-10T12:31:00.000000000Z" }));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume with { EventUtc = "2022-06-10T12:30:01.900000000Z" }));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume with { EventUtc = "2022-06-10T12:31:00.000000000Z", ReceivedUtc = "2022-06-10T12:31:00.000000001Z" }));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume, _halt with { ReceivedUtc = "2022-06-10T12:32:00.000000000Z" }));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _resume, _halt));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume with { EventUtc = _halt.EventUtc }));
    }

    [Fact]
    public void RefusesMultiplesAndUnknownStatesEvenWithFullResume()
    {
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _prepare, _prepare with { EventUtc = "2022-06-10T12:30:04.000000000Z", ReceivedUtc = "2022-06-10T12:30:04.000000001Z" }, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _prepare with { IsTrading = "~" }, _resume));
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume, _resume with { EventUtc = "2022-06-10T12:30:07.000000000Z", ReceivedUtc = "2022-06-10T12:30:07.000000001Z" }));
    }

    [Fact]
    public void RefusesObservedEqualEventTimesDespiteOrderedReceipts()
    {
        // ESM2 10/06/2022 : la réception ordonnée ne prouve pas l'ordre au timestamp d'événement égal.
        var prepare = new EsInterruptionStatus("2022-06-10T12:30:06.897000000Z", "2022-06-10T12:30:06.922872300Z", "6", "3", "Y");
        var resume = new EsInterruptionStatus("2022-06-10T12:30:06.897000000Z", "2022-06-10T12:30:06.924462882Z", "7", "3", "Y");
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, prepare, resume));
    }

    [Fact]
    public void IgnoresStaleSnapshotsReceivedAfterDecisionButNotDuringMinute()
    {
        var lateSnapshot = _prior with { ReceivedUtc = "2022-06-10T12:31:00.000000001Z" };
        Assert.Equal(2, Verify(_prior, _halt, _resume, lateSnapshot).Transitions.Count);
        var snapshotDuringMinute = _prior with { ReceivedUtc = "2022-06-10T12:30:07.000000001Z" };
        Assert.Throws<InvalidDataException>(() => Verify(_prior, _halt, _resume, snapshotDuringMinute));
    }

    [Fact]
    public void RefusesSessionBoundariesPauseLiquidationAndMissingBar()
    {
        var statuses = new[] { _prior, _halt, _resume };
        void Check(EsReplaySession session) => Assert.Throws<InvalidDataException>(() =>
            EsResolvedInterruption.Verify(session, _start, _start.AddMinutes(1), statuses));
        Check(Session() with { OpenUtc = _start });
        Check(Session() with { CloseUtc = _start.AddMinutes(1) });
        Check(Session() with { LiquidationBarStartUtc = _start });
        Check(Session() with { MissingBarMinutes = [_start] });
        Check(Session() with { MissingBarMinutes = [_start.AddMinutes(-1)] });
        Check(Session() with { Breaks = [new(_start, _start.AddMinutes(1))] });
        Check(Session() with { Breaks = [new(_start.AddMinutes(-1), _start)] });
        Check(Session() with { Breaks = [new(_start.AddMinutes(1), _start.AddMinutes(2))] });
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruption.Verify(Session(), _start, _start.AddMinutes(1).AddTicks(-1), statuses));
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruption.Verify(Session(), _start, _start.AddMinutes(1).AddTicks(1), statuses));
    }
}
