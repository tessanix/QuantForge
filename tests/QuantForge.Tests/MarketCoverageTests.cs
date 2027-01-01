using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class MarketCoverageTests : IDisposable
{
    private readonly TemporaryWorkspace _workspace = new("qf-coverage-");
    private const string Day = "2023-01-03T";
    private const string Start = Day + "14:00:00Z";
    private const string End = Day + "14:05:00Z";

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void DistinguishesClosuresFromFullMinutesAndUsesOnlyReceivedStatuses()
    {
        Prepare();
        var report = Analyze();
        Assert.Equal(3, report.ExpectedFullMinutes);
        Assert.Equal(2, report.FullyInside);
        Assert.Equal(1, report.MissingFullMinutes);
        Assert.Equal(1, report.BoundaryOverlap);
        Assert.Equal(0, report.Outside);
        Assert.Equal(1, report.LongestObservationGapMinutes);
        Assert.Equal(2m / 3, report.CoverageFraction);
        var gap = Assert.Single(report.Diagnostics);
        Assert.Equal("MissingFullMinute", gap.Kind);
        Assert.Equal(1, gap.MinuteUtc.Minute);
        Assert.Equal("7", gap.Prior!.Action);
        Assert.Equal(1, gap.EqualEvents);
    }

    [Theory]
    [InlineData("ESH3.csv")]
    [InlineData("ESH3/ohlcv-1m.csv")]
    public void RejectsChangedInputs(string file)
    {
        Prepare();
        File.AppendAllText(_workspace.PathFor(file), "x");
        Assert.Throws<InvalidDataException>(() => Analyze());
    }

    [Fact]
    public void RejectsUnorderedBarsEvenWhenFingerprintMatches()
    {
        Prepare(reverse: true);
        Assert.Throws<InvalidDataException>(() => Analyze());
    }

    [Fact]
    public void ReportsUnplannedBreakAtStartOfAffectedMinute()
    {
        Prepare(reason: 9);
        var pause = Assert.Single(Analyze().Diagnostics, d => d.Kind == "UnscheduledOrUnknownBreak");
        Assert.Equal(2, pause.MinuteUtc.Minute);
        Assert.Equal("1", pause.Prior!.Action);
    }

    [Fact]
    public void RejectsStatusReceivedBeforeSegmentEvenWhenFingerprintMatches()
    {
        Prepare(early: true);
        Assert.Throws<InvalidDataException>(() => Analyze());
    }

    private MarketCoverageReport Analyze() =>
        MarketCoverage.Analyze(_workspace.PathFor("."), _workspace.PathFor("."), _workspace.PathFor("calendar.json"));

    private void Prepare(bool reverse = false, int reason = 1, bool early = false)
    {
        Directory.CreateDirectory(_workspace.PathFor("ESH3"));
        var status = _workspace.PathFor("ESH3.csv");
        File.WriteAllText(status,
            "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol\n" +
            $"{Day}14:00:00.000000000Z,{Day}14:00:00.000000000Z,18,1,123,7,1,0,Y,Y,~,ESH3\n" +
            $"{Day}14:01:00.000000001Z,{Day}14:01:00.000000000Z,18,1,123,1,1,0,N,N,~,ESH3\n");
        if (early) File.WriteAllText(status, File.ReadAllText(status).Replace("14:00:00.", "13:59:59."));
        var bars = _workspace.PathFor("ESH3/ohlcv-1m.csv");
        var minutes = reverse ? new[] { 4, 2, 0 } : new[] { 0, 2, 4 };
        File.WriteAllText(bars, "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume\n" +
            string.Concat(minutes.Select(i => $"{Day}14:0{i}:00Z,{Day}14:0{i+1}:00Z,{Day}14:0{i+1}:00Z,1,1,1,1,1\n")));
        var sha = Hash(status);
        Write("ESH3/manifest.json", new
        {
            rawSymbol = "ESH3", instrumentId = "123", dataset = "GLBX.MDP3", startUtc = Start, endUtc = End,
            normalizedSha256 = Hash(bars), rowCount = minutes.Length
        });
        Write("databento-status-evidence-v1.json", new
        {
            source = EsMissingBarEvidence.SourceName,
            statusCoverageAssumption = EsMissingBarEvidence.RequiredCoverageAssumption,
            segments = new[] { new { contractId = "ESH3", instrumentId = "123", startUtc = Start, endUtc = End, statusSha256 = sha } }
        });
        Write("calendar.json", new
        {
            sourceFiles = new[] { new { symbol = "ESH3", sha256 = sha } },
            sessions = new[] { new
            {
                symbol = "ESH3", instrumentId = "123",
                open = new { eventUtc = Day + "14:00:00.000000000Z", reason = 1 },
                close = new { eventUtc = Day + "14:05:00.000000000Z", reason = 1 },
                breaks = new[] { new
                {
                    start = new { eventUtc = Day + "14:02:00.000000001Z", reason },
                    end = new { eventUtc = Day + "14:04:00.000000000Z", reason = 1 }
                } }
            } }
        });
    }

    private void Write(string file, object value) =>
        File.WriteAllText(_workspace.PathFor(file), JsonSerializer.Serialize(value));

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
}
