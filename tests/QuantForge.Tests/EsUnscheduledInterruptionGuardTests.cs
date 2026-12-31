using System.Security.Cryptography;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsUnscheduledInterruptionGuardTests
{
    private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
    private const string Prior = "2023-12-12T04:19:00.000000000Z,2023-12-12T04:19:00.000000000Z,18,1,17077,7,1,0,Y,Y,~,ESH4";
    private const string Open = "2023-12-12T04:20:00.000000010Z,2023-12-12T04:20:00.000000000Z,18,1,17077,7,1,0,Y,Y,~,ESH4";
    private const string Close = "2023-12-12T04:24:00.000000010Z,2023-12-12T04:24:00.000000000Z,18,1,17077,12,1,0,N,N,~,ESH4";
    private static readonly DateTimeOffset _open = new(2023, 12, 12, 4, 20, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _close = new(2023, 12, 12, 4, 24, 0, TimeSpan.Zero);

    private sealed class StatusDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "quantforge-guard-" + Guid.NewGuid().ToString("N"));

        public StatusDirectory() => Directory.CreateDirectory(Path);

        public EsStatusEvidenceManifest Write(params string[] rows)
        {
            var file = System.IO.Path.Combine(Path, "ESH4.csv");
            File.WriteAllLines(file, [Header, .. rows]);
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
            return new(EsMissingBarEvidence.SourceName, EsMissingBarEvidence.RequiredCoverageAssumption,
                [new("ESH4", "17077", _open.AddMinutes(-20), _close.AddMinutes(20), hash)]);
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private static EsReplaySession Session() => new(_open, _close, _close.AddMinutes(-1));

    private static string Row(
        string received,
        string eventTime,
        string action,
        string reason,
        string trading
    ) => $"{received},{eventTime},18,1,17077,{action},{reason},0,{trading},Y,~,ESH4";

    [Fact]
    public void ReportsIntraminuteMarketInterruptionWithoutRounding()
    {
        using var temp = new StatusDirectory();
        var row = Row("2023-12-12T04:21:23.123456789Z", "2023-12-12T04:21:23.123456700Z", "1", "3", "N");
        var manifest = temp.Write(Prior, Open, row, Close);
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal("ESH4", incident.ContractId);
        Assert.Equal("17077", incident.InstrumentId);
        Assert.Equal("2023-12-12T04:21:23.123456700Z", incident.EventUtc);
        Assert.Equal("2023-12-12T04:21:23.123456789Z", incident.ReceivedUtc);
        Assert.Equal("1", incident.Action);
        Assert.Equal("3", incident.Reason);
        Assert.Equal("N", incident.IsTrading);
        Assert.Equal(manifest.Segments[0].StatusSha256, incident.StatusSha256);
    }

    [Fact]
    public void UnknownStatusIsAnIncidentRegardlessOfReason()
    {
        using var temp = new StatusDirectory();
        var row = Row("2023-12-12T04:21:00.000000001Z", "2023-12-12T04:21:00.000000000Z", "7", "1", "~");
        var manifest = temp.Write(Prior, Open, row, Close);
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal("~", incident.IsTrading);
        Assert.Equal("1", incident.Reason);
    }

    [Fact]
    public void ChecksBothClocksAndUsesInclusiveOpenExclusiveClose()
    {
        using var temp = new StatusDirectory();
        var receivedAtOpen = Row("2023-12-12T04:20:00.000000000Z", "2023-12-12T04:19:59.999999999Z", "1", "3", "N");
        var eventAtOpen = Row("2023-12-12T04:20:00.000000001Z", "2023-12-12T04:20:00.000000000Z", "1", "3", "N");
        var eventBeforeClose = Row("2023-12-12T04:24:00.000000001Z", "2023-12-12T04:23:59.999999999Z", "1", "3", "N");
        var atClose = Row("2023-12-12T04:24:00.000000000Z", "2023-12-12T04:24:00.000000000Z", "1", "3", "N");
        var manifest = temp.Write(Prior, receivedAtOpen, eventAtOpen, Open, atClose, eventBeforeClose, Close);
        var incidents = EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest);
        Assert.Equal(3, incidents.Count);
        Assert.Equal(receivedAtOpen.Split(',')[0], incidents[0].ReceivedUtc);
        Assert.Equal(eventAtOpen.Split(',')[1], incidents[1].EventUtc);
        Assert.Equal(eventBeforeClose.Split(',')[1], incidents[2].EventUtc);
    }

    [Fact]
    public void IgnoresStatusesOutsideSessionAndChecksInsidePlannedBreak()
    {
        using var temp = new StatusDirectory();
        var after = Row("2023-12-12T04:24:01.000000000Z", "2023-12-12T04:24:00.000000000Z", "1", "3", "N");
        var manifest = temp.Write(Prior, Open, Close, after);
        Assert.Empty(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        var duringBreak = Row("2023-12-12T04:21:30.000000001Z", "2023-12-12T04:21:30.000000000Z", "1", "3", "N");
        var scheduledStart = Row("2023-12-12T04:21:00.000000001Z", "2023-12-12T04:21:00.000000000Z", "1", "1", "N");
        var scheduledResume = Row("2023-12-12T04:22:00.000000001Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        manifest = temp.Write(Prior, Open, scheduledStart, duringBreak, scheduledResume, Close, after);
        var session = Session() with { Breaks = [new(_open.AddMinutes(1), _open.AddMinutes(2))] };
        Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        var unknownDuringBreak = Row("2023-12-12T04:21:30.000000001Z", "2023-12-12T04:21:30.000000000Z", "1", "1", "~");
        manifest = temp.Write(Prior, Open, scheduledStart, unknownDuringBreak, scheduledResume, Close, after);
        Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        foreach (var (action, reason) in new[] { ("1", "0"), ("8", "2") })
        {
            var unexpected = Row("2023-12-12T04:21:30.000000001Z", "2023-12-12T04:21:30.000000000Z", action, reason, "N");
            manifest = temp.Write(Prior, Open, scheduledStart, unexpected, scheduledResume, Close, after);
            var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
            Assert.Equal(reason, incident.Reason);
        }
    }

    [Fact]
    public void DoesNotIgnoreAnAdverseMidnightSnapshotReceivedDuringSession()
    {
        using var temp = new StatusDirectory();
        var open = new DateTimeOffset(2023, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var snapshot = Row("2023-12-13T00:00:00.000000000Z", "2023-12-12T21:00:00.000000000Z", "1", "3", "N");
        var opening = Row("2023-12-13T00:00:00.000000010Z", "2023-12-13T00:00:00.000000000Z", "7", "1", "Y");
        var closing = Row("2023-12-13T00:05:00.000000010Z", "2023-12-13T00:05:00.000000000Z", "12", "1", "N");
        var original = temp.Write(snapshot, opening, closing);
        var segment = original.Segments[0] with { StartUtc = open.AddHours(-2), EndUtc = open.AddHours(2) };
        var session = new EsReplaySession(open, open.AddMinutes(5), open.AddMinutes(4));
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path,
            original with { Segments = [segment] }));
        Assert.Equal(snapshot.Split(',')[0], incident.ReceivedUtc);
        Assert.Equal(snapshot.Split(',')[1], incident.EventUtc);
    }

    [Fact]
    public void RequiresObservedOpeningAndClosingRatherThanAnOldSnapshot()
    {
        using var temp = new StatusDirectory();
        var oldSnapshot = Row("2023-12-12T04:20:00.000000000Z", "2023-12-12T04:19:00.000000000Z", "7", "1", "Y");
        var manifest = temp.Write(Prior, oldSnapshot, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));

        manifest = temp.Write(Prior, Open);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));

        var tooLateOpening = Row("2023-12-12T04:21:00.000000000Z", "2023-12-12T04:20:00.000000000Z", "7", "1", "Y");
        manifest = temp.Write(Prior, tooLateOpening, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));

        manifest = temp.Write(Prior, Open, Close);
        var segment = manifest.Segments[0] with { EndUtc = _close };
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment] }));
        var unexpectedOpenReason = Open.Replace(",7,1,0,Y,", ",7,3,0,Y,");
        manifest = temp.Write(Prior, unexpectedOpenReason, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        var unexpectedCloseReason = Close.Replace(",12,1,0,N,", ",12,3,0,N,");
        manifest = temp.Write(Prior, Open, unexpectedCloseReason);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
    }

    [Fact]
    public void ScheduledClosureInsideAnUndeclaredPauseIsAnIncident()
    {
        using var temp = new StatusDirectory();
        var pauseStart = Row("2023-12-12T04:21:00.000000010Z", "2023-12-12T04:21:00.000000000Z", "1", "1", "N");
        var resume = Row("2023-12-12T04:22:00.000000010Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        var manifest = temp.Write(Prior, Open, pauseStart, resume, Close);
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal("1", incident.Reason);
        var validBreak = Session() with { Breaks = [new(_open.AddMinutes(1), _open.AddMinutes(2))] };
        Assert.Empty(EsUnscheduledInterruptionGuard.Inspect([validBreak], temp.Path, manifest));
        var invalidBreak = Session() with { Breaks = [new(_open, _open.AddMinutes(2))] };
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([invalidBreak], temp.Path, manifest));
    }

    [Fact]
    public void RequiresObservedScheduledPauseAndTimelyResume()
    {
        using var temp = new StatusDirectory();
        var session = Session() with { Breaks = [new(_open.AddMinutes(1), _open.AddMinutes(2))] };
        var pauseStart = Row("2023-12-12T04:21:00.000000010Z", "2023-12-12T04:21:00.000000000Z", "1", "1", "N");
        var resume = Row("2023-12-12T04:22:00.000000010Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        var manifest = temp.Write(Prior, Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        manifest = temp.Write(Prior, Open, pauseStart, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        var lateResume = Row("2023-12-12T04:23:00.000000000Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        manifest = temp.Write(Prior, Open, pauseStart, lateResume, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        var invalidReason = pauseStart.Replace(",1,1,0,N,", ",1,3,0,N,");
        manifest = temp.Write(Prior, Open, invalidReason, resume, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        var invalidResumeReason = resume.Replace(",7,1,0,Y,", ",7,3,0,Y,");
        manifest = temp.Write(Prior, Open, pauseStart, invalidResumeReason, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        manifest = temp.Write(Prior, Open, pauseStart, resume, Close);
        Assert.Empty(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
    }

    [Fact]
    public void ReportsUnpairedPriceIndicationAndAcceptsOnlyPairedBoundaryIndications()
    {
        using var temp = new StatusDirectory();
        var openingIndication = Row("2023-12-12T04:20:00.000000001Z", "2023-12-12T04:20:00.000000000Z", "6", "1", "Y");
        var isolated = Row("2023-12-12T04:21:30.000000001Z", "2023-12-12T04:21:30.000000000Z", "6", "3", "Y");
        var manifest = temp.Write(Prior, openingIndication, Open, isolated, Close);
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal("6", incident.Action);
        Assert.Equal(isolated.Split(',')[1], incident.EventUtc);

        var lateOpeningIndication = Row("2023-12-12T04:20:00.000000011Z", "2023-12-12T04:20:00.000000000Z", "6", "1", "Y");
        manifest = temp.Write(Prior, Open, lateOpeningIndication, Close);
        incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal(lateOpeningIndication.Split(',')[0], incident.ReceivedUtc);
        var unexpectedReason = openingIndication.Replace(",6,1,0,Y,", ",6,3,0,Y,");
        manifest = temp.Write(Prior, unexpectedReason, Open, Close);
        incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        Assert.Equal("3", incident.Reason);
        var unexpectedResume = Open.Replace(",7,1,0,Y,", ",7,3,0,Y,");
        manifest = temp.Write(Prior, openingIndication, unexpectedResume, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));

        var session = Session() with { Breaks = [new(_open.AddMinutes(1), _open.AddMinutes(2))] };
        var pause = Row("2023-12-12T04:21:00.000000001Z", "2023-12-12T04:21:00.000000000Z", "1", "1", "N");
        var indication = Row("2023-12-12T04:22:00.000000001Z", "2023-12-12T04:22:00.000000000Z", "6", "1", "Y");
        var resume = Row("2023-12-12T04:22:00.000000002Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        manifest = temp.Write(Prior, openingIndication, Open, pause, indication, resume, Close);
        Assert.Empty(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        var delayedIndication = Row("2023-12-12T04:22:00.000000003Z", "2023-12-12T04:22:00.000000000Z", "6", "1", "Y");
        manifest = temp.Write(Prior, openingIndication, Open, pause, indication, resume, delayedIndication, Close);
        incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        Assert.Equal(delayedIndication.Split(',')[0], incident.ReceivedUtc);
    }

    [Fact]
    public void TradingInsideADeclaredPauseIsAnIncidentOnEitherClock()
    {
        using var temp = new StatusDirectory();
        var session = Session() with { Breaks = [new(_open.AddMinutes(1), _open.AddMinutes(2))] };
        var pauseStart = Row("2023-12-12T04:21:00.000000010Z", "2023-12-12T04:21:00.000000000Z", "1", "1", "N");
        var earlyTrading = Row("2023-12-12T04:21:30.000000010Z", "2023-12-12T04:21:30.000000000Z", "7", "1", "Y");
        var resume = Row("2023-12-12T04:22:00.000000010Z", "2023-12-12T04:22:00.000000000Z", "7", "1", "Y");
        var manifest = temp.Write(Prior, Open, pauseStart, earlyTrading, resume, Close);
        var incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        Assert.Equal("Y", incident.IsTrading);

        var delayedBeforePause = Row("2023-12-12T04:21:00.000000001Z", "2023-12-12T04:20:59.999999999Z", "7", "1", "Y");
        manifest = temp.Write(Prior, Open, delayedBeforePause, pauseStart, resume, Close);
        incident = Assert.Single(EsUnscheduledInterruptionGuard.Inspect([session], temp.Path, manifest));
        Assert.Equal("2023-12-12T04:21:00.000000001Z", incident.ReceivedUtc);
    }

    [Fact]
    public void RefusesMissingOrAmbiguousCoverageAndUntrustedAssumptions()
    {
        using var temp = new StatusDirectory();
        var manifest = temp.Write(Prior, Open, Close);
        var segment = manifest.Segments[0];
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([], temp.Path, manifest));
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Source = "other" }));
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { StatusCoverageAssumption = "Verified" }));
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment with { EndUtc = _close.AddMinutes(-1) }] }));
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment, segment] }));
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment, segment with { ContractId = "ESM4" }] }));
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect(
            [Session() with { OpenUtc = _open.ToOffset(TimeSpan.FromHours(1)) }], temp.Path, manifest));
    }

    [Fact]
    public void RefusesWrongHashIdentityMalformedFileAndNonMonotonicTimes()
    {
        using var temp = new StatusDirectory();
        var manifest = temp.Write(Prior, Open, Close);
        var segment = manifest.Segments[0];
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment with { StatusSha256 = new string('0', 64) }] }));
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment with { InstrumentId = "99" }] }));
        Assert.Throws<ArgumentException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path,
            manifest with { Segments = [segment with { InstrumentId = "017077" }] }));
        var bad = Prior.Replace(",18,1,17077,", ",33,1,17077,");
        manifest = temp.Write(bad, Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",12,1,0,Y,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",1,1,0,Y,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",7,1,0,N,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        foreach (var action in new[] { "3", "8", "9", "10", "13", "15" })
        {
            manifest = temp.Write(Prior.Replace(",7,1,0,Y,", $",{action},1,0,Y,"), Open, Close);
            Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        }
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",7,03,0,Y,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",99,1,0,Y,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write(Prior.Replace(",7,1,0,Y,", ",07,1,0,Y,"), Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        foreach (var action in new[] { "2", "4", "5", "11", "14" })
        {
            manifest = temp.Write(Prior.Replace(",7,1,0,Y,", $",{action},1,0,Y,"), Open, Close);
            Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        }
        manifest = temp.Write(Prior, Prior, Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        var futureEvent = Prior.Replace("04:19:00.000000000Z,18", "04:19:00.000000001Z,18");
        manifest = temp.Write(futureEvent, Open, Close);
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
        manifest = temp.Write();
        Assert.Throws<InvalidDataException>(() => EsUnscheduledInterruptionGuard.Inspect([Session()], temp.Path, manifest));
    }
}
