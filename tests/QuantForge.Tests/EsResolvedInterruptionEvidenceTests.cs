using System.Security.Cryptography;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsResolvedInterruptionEvidenceTests
{
    private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
    private static readonly DateTimeOffset _open = new(2023, 12, 12, 4, 20, 0, TimeSpan.Zero);
    private const string Open = "2023-12-12T04:20:00.000000010Z,2023-12-12T04:20:00.000000000Z,18,1,17077,7,1,0,Y,Y,~,ESH4";
    private const string Halt = "2023-12-12T04:21:10.000000010Z,2023-12-12T04:21:10.000000000Z,18,1,17077,1,3,0,N,Y,~,ESH4";
    private const string Resume = "2023-12-12T04:21:30.000000010Z,2023-12-12T04:21:30.000000000Z,18,1,17077,7,3,0,Y,Y,~,ESH4";
    private const string Close = "2023-12-12T04:25:00.000000010Z,2023-12-12T04:25:00.000000000Z,18,1,17077,12,1,0,N,N,~,ESH4";

    [Fact]
    public void ReturnsOneBoundProofWithNanosecondTransitions()
    {
        using var sample = new Sample();
        var manifest = sample.Write(Open, Halt, Resume, Close);
        var proof = Assert.Single(EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, manifest));
        Assert.Equal("ESH4", proof.ContractId);
        Assert.Equal("17077", proof.InstrumentId);
        Assert.Equal(manifest.Segments[0].StatusSha256, proof.StatusSha256);
        Assert.Equal(_open.AddMinutes(1), proof.Interruption.MinuteStartUtc);
        Assert.Equal("2023-12-12T04:21:10.000000010Z", proof.Interruption.Transitions[0].ReceivedUtc);
        Assert.Equal("2023-12-12T04:21:30.000000000Z", proof.Interruption.Transitions[1].EventUtc);
    }

    [Fact]
    public void NoIncidentRequiresNoSpecialMinute()
    {
        using var sample = new Sample();
        var manifest = sample.Write(Open, Close);
        Assert.Empty(EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, manifest));
    }

    [Fact]
    public void RejectsUnknownAndReportsOriginalClocks()
    {
        using var sample = new Sample();
        var unknown = Halt.Replace(",1,3,0,N,Y,~,", ",7,1,0,~,Y,~,");
        var manifest = sample.Write(Open, unknown, Resume, Close);
        var error = Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, manifest));
        Assert.Contains("ESH4", error.Message);
        Assert.Contains("2023-12-12T04:21:10.000000000Z", error.Message);
        Assert.Contains("2023-12-12T04:21:10.000000010Z", error.Message);
    }

    [Fact]
    public void RejectsIncompleteLateAndRepeatedInterruptions()
    {
        using var sample = new Sample();
        var noResume = sample.Write(Open, Halt, Close);
        var error = Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, noResume));
        Assert.Contains("minute", error.Message);
        Assert.Contains("2023-12-12T04:21:10.000000000Z", error.Message);

        var late = Resume.Replace("04:21:30.000000010Z", "04:22:00.000000010Z");
        var lateManifest = sample.Write(Open, Halt, late, Close);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, lateManifest));

        var again = Halt.Replace("04:21:10", "04:21:40");
        var repeatedManifest = sample.Write(Open, Halt, Resume, again, Close);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, repeatedManifest));
    }

    [Fact]
    public void RequiresEveryIndicationToBelongToAResolvedInterruption()
    {
        using var sample = new Sample();
        const string indication = "2023-12-12T04:21:20.000000010Z,2023-12-12T04:21:20.000000000Z,18,1,17077,6,3,0,Y,Y,~,ESH4";
        var good = sample.Write(Open, Halt, indication, Resume, Close);
        var proof = Assert.Single(EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, good));
        Assert.Equal(new[] { "1", "6", "7" }, proof.Interruption.Transitions.Select(item => item.Action));

        var alone = sample.Write(Open, indication, Resume, Close);
        var error = Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, alone));
        Assert.Contains("interruption absente", error.Message);
        Assert.Contains("2023-12-12T04:21:20.000000000Z", error.Message);
        var resumeAlone = sample.Write(Open, Resume, Close);
        error = Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, resumeAlone));
        Assert.Contains("interruption absente", error.Message);
        Assert.Contains("2023-12-12T04:21:30.000000000Z", error.Message);

        var sameEvent = indication.Replace("04:21:20.000000000Z", "04:21:30.000000000Z")
            .Replace("04:21:20.000000010Z", "04:21:30.000000001Z");
        var ambiguous = sample.Write(Open, Halt, sameEvent, Resume, Close);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, ambiguous));
    }

    [Fact]
    public void EqualEventVariantIsExplicitAndChecksCompleteBoundEvidence()
    {
        using var sample = new Sample();
        var openingIndication = Open.Replace("000000010Z", "000000001Z").Replace(",7,1,0,Y,Y,~,", ",6,1,0,Y,Y,~,");
        var snapshot = Open.Replace("04:20:00.000000010Z", "04:20:59.000000000Z");
        var indication = Resume.Replace("04:21:30.000000010Z", "04:21:30.000000001Z").Replace(",7,3,0,Y,Y,~,", ",6,3,0,Y,Y,~,");
        var manifest = sample.Write(openingIndication, Open, snapshot, Halt, indication, Resume, Close);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, manifest));
        var proof = Assert.Single(EsResolvedInterruptionEvidence.InspectEqualEventVariant([sample.Session], sample.Path, manifest));
        Assert.Equal(new[] { "1", "6", "7" }, proof.Interruption.Transitions.Select(item => item.Action));
        Assert.Equal(manifest.Segments[0].StatusSha256, proof.StatusSha256);
        Assert.Equal(proof.Interruption.Transitions[1].EventUtc, proof.Interruption.Transitions[2].EventUtc);
    }

    [Fact]
    public void EqualEventPreflightRejectsContradictorySnapshotReceivedAfterMinute()
    {
        using var sample = new Sample();
        var openingIndication = Open.Replace("000000010Z", "000000001Z").Replace(",7,1,0,Y,Y,~,", ",6,1,0,Y,Y,~,");
        var snapshot = Open.Replace("04:20:00.000000010Z", "04:20:59.000000000Z");
        var indication = Resume.Replace("04:21:30.000000010Z", "04:21:30.000000001Z").Replace(",7,3,0,Y,Y,~,", ",6,3,0,Y,Y,~,");
        var contradiction = Open.Replace("04:20:00.000000010Z", "04:22:30.000000000Z")
            .Replace(",7,1,0,Y,Y,~,", ",1,1,0,N,Y,~,");
        var rows = new[] { openingIndication, Open, snapshot, Halt, indication, Resume, contradiction, Close };
        var statuses = rows.Select(row =>
        {
            var fields = row.Split(',');
            return new EsInterruptionStatus(fields[1], fields[0], fields[5], fields[6], fields[8]);
        }).ToArray();
        var proof = EsEqualEventInterruption.Verify(sample.Session, _open.AddMinutes(1), _open.AddMinutes(2), statuses);
        Assert.Equal(3, proof.Transitions.Count);
        var manifest = sample.Write(rows);
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.InspectEqualEventVariant([sample.Session], sample.Path, manifest));
    }

    [Fact]
    public void RejectsChangedOrMismatchedStatusFile()
    {
        using var sample = new Sample();
        var manifest = sample.Write(Open, Halt, Resume, Close);
        File.AppendAllText(System.IO.Path.Combine(sample.Path, "ESH4.csv"), "tampered");
        Assert.Throws<InvalidDataException>(() => EsResolvedInterruptionEvidence.Inspect([sample.Session], sample.Path, manifest));
    }

    private sealed class Sample : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "qf-interruption-evidence-" + Guid.NewGuid().ToString("N"));
        public EsReplaySession Session => new(_open, _open.AddMinutes(5), _open.AddMinutes(4));

        public Sample() => Directory.CreateDirectory(Path);

        public EsStatusEvidenceManifest Write(params string[] rows)
        {
            var file = System.IO.Path.Combine(Path, "ESH4.csv");
            File.WriteAllLines(file, [Header, .. rows]);
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
            return new(EsMissingBarEvidence.SourceName, EsMissingBarEvidence.RequiredCoverageAssumption,
                [new("ESH4", "17077", _open.AddMinutes(-1), _open.AddMinutes(6), hash)]);
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
