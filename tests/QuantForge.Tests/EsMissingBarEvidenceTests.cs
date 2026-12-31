using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsMissingBarEvidenceTests
{
    private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
    private const string Prior = "2023-12-12T00:00:00.000000000Z,2023-12-11T23:00:00.000000000Z,18,1,17077,7,1,0,Y,Y,~,ESH4";
    private const string Later = "2023-12-12T22:00:00.002144024Z,2023-12-12T22:00:00.000000000Z,18,1,17077,12,1,0,N,N,~,ESH4";
    private static readonly DateTimeOffset _minute = new(2023, 12, 12, 4, 21, 0, TimeSpan.Zero);

    private sealed class StatusDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "quantforge-status-" + Guid.NewGuid().ToString("N"));

        public StatusDirectory() => Directory.CreateDirectory(Path);

        public string Write(params string[] rows)
        {
            var file = System.IO.Path.Combine(Path, "ESH4.csv");
            File.WriteAllLines(file, [Header, .. rows]);
            return file;
        }

        public EsStatusEvidenceManifest Manifest()
        {
            var file = System.IO.Path.Combine(Path, "ESH4.csv");
            var hash = File.Exists(file) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant() : new string('0', 64);
            return new(EsMissingBarEvidence.SourceName, EsMissingBarEvidence.RequiredCoverageAssumption,
                [new("ESH4", "17077", new(2023, 12, 11, 22, 0, 0, TimeSpan.Zero),
                    new(2023, 12, 13, 0, 0, 0, TimeSpan.Zero), hash)]);
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private static Dictionary<DateTimeOffset, string> Expected(DateTimeOffset? minute = null, string symbol = "ESH4") =>
        new() { [minute ?? _minute] = symbol };

    [Fact]
    public void CompleteStatusEvidenceRecordsExactNanosecondsAndHashButLabelsAssumption()
    {
        using var temp = new StatusDirectory();
        var file = temp.Write(Prior, Later);
        var result = EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest());
        var evidence = Assert.Single(result).Value;
        Assert.Equal(_minute, evidence.MinuteUtc);
        Assert.Equal("ESH4", evidence.ContractId);
        Assert.Equal("17077", evidence.InstrumentId);
        Assert.Equal("2023-12-12T00:00:00.000000000Z", evidence.LastStatusReceivedUtc);
        Assert.Equal("2023-12-11T23:00:00.000000000Z", evidence.LastStatusEventUtc);
        Assert.Equal("7", evidence.LastStatusAction);
        Assert.Equal("Y", evidence.LastStatusTrading);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant(), evidence.StatusSha256);
        Assert.Equal("Databento GLBX.MDP3", evidence.Source);
        Assert.Equal("AssumedCompleteSourceNoTrades", evidence.Assumption);
        Assert.Equal("AssumedCompleteStatusFeed", evidence.StatusCoverageAssumption);
    }

    [Fact]
    public void PreservesNonzeroNanosecondsAndAcceptsUppercaseHash()
    {
        using var temp = new StatusDirectory();
        var prior = Prior.Replace("00:00:00.000000000Z", "00:00:00.123456789Z")
            .Replace("23:00:00.000000000Z", "23:00:00.987654321Z");
        temp.Write(prior, Later);
        var manifest = temp.Manifest();
        manifest = manifest with { Segments = [manifest.Segments[0] with { StatusSha256 = manifest.Segments[0].StatusSha256.ToUpperInvariant() }] };
        var evidence = EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest)[_minute];
        Assert.Equal("2023-12-12T00:00:00.123456789Z", evidence.LastStatusReceivedUtc);
        Assert.Equal("2023-12-11T23:00:00.987654321Z", evidence.LastStatusEventUtc);
    }

    [Fact]
    public void RequiresExplicitAssumptionAndValidMinuteAndFileName()
    {
        using var temp = new StatusDirectory();
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, "", temp.Manifest()));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, "Verified", temp.Manifest()));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(_minute.ToOffset(TimeSpan.FromHours(1))), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(_minute.AddSeconds(1)), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(symbol: "../ESH4"), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(Expected(symbol: "ESH4.csv"), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Fact]
    public void RequiresAPreviousOpenStatus()
    {
        using var temp = new StatusDirectory();
        temp.Write(Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        temp.Write(Prior.Replace(",Y,Y,~,", ",N,Y,~,"), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        temp.Write(Prior.Replace(",Y,Y,~,", ",~,Y,~,"), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Theory]
    [InlineData("12")]
    [InlineData("6")]
    [InlineData("1")]
    [InlineData("0")]
    public void RefusesOpenFlagWithoutExplicitTradingAction(string action)
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior.Replace(",7,1,0,Y,", $",{action},1,0,Y,"), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Fact]
    public void AllowsStatusAtStartOrExactlyAtEndButNotOneNanosecondInside()
    {
        using var temp = new StatusDirectory();
        var atStart = Prior.Replace("2023-12-12T00:00:00.000000000Z", "2023-12-12T04:21:00.000000000Z");
        var atEnd = Later.Replace("2023-12-12T22:00:00.002144024Z", "2023-12-12T04:22:00.000000000Z")
            .Replace("2023-12-12T22:00:00.000000000Z", "2023-12-12T04:22:00.000000000Z");
        temp.Write(atStart, atEnd);
        var result = EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest());
        Assert.Equal("2023-12-12T04:21:00.000000000Z", result[_minute].LastStatusReceivedUtc);
        temp.Write(Prior, atStart.Replace("04:21:00.000000000Z", "04:21:00.000000001Z"), atEnd);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        var beforeEnd = atEnd.Replace("04:22:00.000000000Z", "04:21:59.999999999Z");
        temp.Write(Prior, beforeEnd);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Theory]
    [InlineData("2023-12-12T00:00:00Z")]
    [InlineData("2023-12-12T00:00:00.00000000Z")]
    [InlineData("2023-12-12T00:00:00.000000000+00:00")]
    [InlineData("2023-02-30T00:00:00.000000000Z")]
    public void RefusesInvalidReceivedTimestamps(string timestamp)
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior.Replace("2023-12-12T00:00:00.000000000Z", timestamp), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Fact]
    public void RefusesDuplicateOrDisorderedReceiveTimesAndFutureEvents()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Prior);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        temp.Write(Later, Prior);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        temp.Write(Prior.Replace("2023-12-11T23:00:00.000000000Z", "2023-12-12T00:00:00.000000001Z"), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Theory]
    [InlineData(",18,1,17077,", ",33,1,17077,")]
    [InlineData(",18,1,17077,", ",18,2,17077,")]
    [InlineData(",18,1,17077,", ",18,1,abc,")]
    [InlineData(",7,1,0,", ",bad,1,0,")]
    [InlineData(",Y,Y,~,", ",Y,X,~,")]
    [InlineData(",ESH4", ",ESM4")]
    public void RefusesMalformedOrIncompatibleStatusRows(string original, string replacement)
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior.Replace(original, replacement), Later);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Fact]
    public void RefusesChangedInstrumentAndWrongHeader()
    {
        using var temp = new StatusDirectory();
        var file = temp.Write(Prior, Later.Replace(",17077,", ",17078,"));
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
        File.WriteAllLines(file, ["wrong", Prior]);
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest()));
    }

    [Fact]
    public void ChecksEveryRequestedMinuteAgainstItsLastReceivedStatus()
    {
        using var temp = new StatusDirectory();
        var changed = "2023-12-12T04:22:00.000000001Z,2023-12-12T04:22:00.000000000Z,18,1,17077,7,1,0,Y,Y,~,ESH4";
        temp.Write(Prior, changed, Later);
        var expected = Expected();
        expected.Add(_minute.AddMinutes(2), "ESH4");
        var result = EsMissingBarEvidence.Validate(expected, temp.Path, EsMissingBarEvidence.RequiredAssumption, temp.Manifest());
        Assert.Equal(2, result.Count);
        Assert.Equal("2023-12-12T04:22:00.000000001Z", result[_minute.AddMinutes(2)].LastStatusReceivedUtc);
    }

    [Fact]
    public void ManifestRequiresExplicitSourceCoverageAndOneCoveringSegment()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Later);
        var manifest = temp.Manifest();
        Assert.Throws<ArgumentNullException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, null!));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest with { Source = "other" }));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest with { StatusCoverageAssumption = "Verified" }));
        Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest with { Segments = null! }));
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest with { Segments = [] }));
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption,
            manifest with { Segments = [manifest.Segments[0] with { ContractId = "ESM4" }] }));
    }

    [Fact]
    public void ManifestSupportsStrictCamelCaseJson()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Later);
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        var json = JsonSerializer.Serialize(temp.Manifest(), options);
        var parsed = JsonSerializer.Deserialize<EsStatusEvidenceManifest>(json, options)!;
        Assert.Single(EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, parsed));
    }

    [Fact]
    public void ManifestRejectsWrongHashAndInstrumentAndChangedStatusFile()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Later);
        var manifest = temp.Manifest();
        var segment = manifest.Segments[0];
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption,
            manifest with { Segments = [segment with { StatusSha256 = new string('0', 64) }] }));
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption,
            manifest with { Segments = [segment with { InstrumentId = "17078" }] }));
        temp.Write(Prior, Later.Replace("002144024", "002144025"));
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, manifest));
    }

    [Fact]
    public void ManifestRejectsDuplicateOverlappingMalformedAndNonUtcSegments()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Later);
        var manifest = temp.Manifest();
        var segment = manifest.Segments[0];
        var variants = new[]
        {
            manifest with { Segments = [segment, segment] },
            manifest with { Segments = [segment, segment with { StartUtc = segment.StartUtc.AddMinutes(1) }] },
            manifest with { Segments = [segment with { StatusSha256 = "bad" }] },
            manifest with { Segments = [segment with { InstrumentId = "bad" }] },
            manifest with { Segments = [segment with { ContractId = "../ESH4" }] },
            manifest with { Segments = [segment with { StartUtc = segment.StartUtc.ToOffset(TimeSpan.FromHours(1)) }] },
            manifest with { Segments = [segment with { EndUtc = segment.EndUtc.AddSeconds(1) }] },
            manifest with { Segments = [segment with { EndUtc = segment.StartUtc }] }
        };
        foreach (var variant in variants)
            Assert.Throws<ArgumentException>(() => EsMissingBarEvidence.Validate(
                Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, variant));
    }

    [Fact]
    public void ManifestRequiresFullMinuteCoverageAndPriorStatusWithinCoverage()
    {
        using var temp = new StatusDirectory();
        temp.Write(Prior, Later);
        var manifest = temp.Manifest();
        var segment = manifest.Segments[0];
        var exactlyUntilEnd = manifest with { Segments = [segment with { EndUtc = _minute.AddMinutes(1) }] };
        Assert.Single(EsMissingBarEvidence.Validate(Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, exactlyUntilEnd));
        var tooEarly = manifest with { Segments = [segment with { EndUtc = _minute }] };
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, tooEarly));
        var noCoveredPrior = manifest with { Segments = [segment with { StartUtc = _minute }] };
        Assert.Throws<InvalidDataException>(() => EsMissingBarEvidence.Validate(
            Expected(), temp.Path, EsMissingBarEvidence.RequiredAssumption, noCoveredPrior));
    }
}
