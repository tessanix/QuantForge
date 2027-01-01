using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class CliDiagnosticCompleteTests
{
    [Fact]
    public async Task FetchBarsRejectsMissingCredentialsBeforeConnecting()
    {
        var result = await Run("fetch-bars", "AAPL", "2023-01-03T14:30:00Z", "2023-01-03T14:35:00Z");
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("ALPACA_API_KEY", result.Stderr);
        Assert.Contains("ALPACA_API_SECRET", result.Stderr);
    }

    [Fact]
    public async Task CompareEsDataExcludesTheDifferentVolumeAtTheEndBoundary()
    {
        using var sample = new SyntheticData();
        var local = Path.Combine(Path.GetDirectoryName(sample.RawPath)!, "local.csv");
        await File.WriteAllLinesAsync(local,
        [
            "datetime;open;high;low;close;volume",
            "2022-01-03T20:00:00;100;100.25;99.75;100;10",
            "2022-01-03T20:01:00;100;100.25;99.75;100;99"
        ]);
        var result = await Run("compare-es-data", local, sample.RawPath, "ESH2",
            "2022-01-03T20:00:00Z", "2022-01-03T20:01:00Z");
        Assert.True(result.ExitCode == 0, result.Stderr);
        var summary = JsonElement.Parse(result.Stdout);
        Assert.Equal(1, summary.GetProperty("commonCount").GetInt32());
        Assert.Equal(0, summary.GetProperty("differentMinutes").GetInt32());
    }

    [Fact]
    public async Task VerifyEsProvenanceRejectsAnAlteredRawPartition()
    {
        using var sample = new SyntheticData();
        var inputs = sample.Inputs();
        string[] command = ["verify-es-provenance", inputs[2], inputs[3], inputs[4], inputs[6], inputs[8], inputs[9]];
        var valid = await Run(command);
        Assert.True(valid.ExitCode == 0, valid.Stderr);
        var summary = JsonElement.Parse(valid.Stdout);
        Assert.Equal(122, summary.GetProperty("candleCount").GetInt32());
        Assert.Equal("ESH2", Assert.Single(summary.GetProperty("partitions").EnumerateArray()).GetProperty("contractId").GetString());
        await File.AppendAllTextAsync(sample.RawPath, "altered");
        var invalid = await Run(command);
        Assert.Equal(1, invalid.ExitCode);
        Assert.Empty(invalid.Stdout);
        Assert.Contains("Empreinte OHLCV incorrecte", invalid.Stderr);
    }

    [Fact]
    public async Task GridKeepsResolvedEvidenceAndRejectsAnAlteredPartitionBeforePublication()
    {
        using var sample = new SyntheticData();
        var args = sample.Inputs();
        var direct = await Run(sample.Arguments());
        Assert.True(direct.ExitCode == 0, direct.Stderr);
        var directory = Path.GetDirectoryName(args[1])!;
        var plan = Path.Combine(directory, "grid.json");
        var protocol = Path.Combine(directory, "protocol.md");
        await File.WriteAllTextAsync(protocol, "Interruption synthétique résolue à plat.");
        await File.WriteAllTextAsync(plan, JsonSerializer.Serialize(new
        {
            version = "qf.ichimoku-grid.v1", stage = "Synthetic", protocol, command = args[0],
            data = args[2], sessions = args[3], rolls = args[4], statusDirectory = args[5],
            statusManifest = args[6], coverageAssumption = args[7], normalizedDirectory = args[8],
            rawDirectory = args[9], profiles = new[] { new { id = "resolved", settings = args[1] } },
            includeTrace = true
        }));
        var destination = Path.Combine(directory, "grid");
        var grid = await Run(["explore", plan, destination]);
        Assert.True(grid.ExitCode == 0, grid.Stderr);
        var row = Assert.Single(CampaignStore.Read(destination));
        Assert.Equal("Complete", row.Status);
        var proof = CampaignStore.ReadEvidence(destination, 1);
        Assert.Equal(Encoding.UTF8.GetBytes(direct.Stdout), Convert.FromBase64String(proof["trace"]!.GetValue<string>()));
        var roles = proof["manifest"]!["inputs"]!.AsArray().Select(i => i!["role"]!.GetValue<string>()).ToArray();
        Assert.Contains("raw:ESH2", roles);
        Assert.Contains("status:ESH2", roles);
        var definition = Path.Combine(directory, "definition.json");
        await File.WriteAllTextAsync(definition, JsonSerializer.Serialize(new
        {
            version = "qf.definition.v1", strategy = "Ichimoku", mode = "Resolved", stage = "Synthetic",
            protocol, config = args[1], inputs = new
            {
                data = args[2], sessions = args[3], rolls = args[4], statusDirectory = args[5],
                statusManifest = args[6], coverageAssumption = args[7], normalizedDirectory = args[8], rawDirectory = args[9]
            }
        }));
        var single = await Run(["experiment-run", definition]);
        Assert.True(single.ExitCode == 0, single.Stderr);
        Assert.Equal(direct.Stdout, single.Stdout);
        var linked = Path.Combine(directory, "linked.json");
        await File.WriteAllTextAsync(linked, JsonSerializer.Serialize(new { version = "qf.definition-grid.v1", definition }));
        var comparison = await Run(["explore", linked, destination + "-linked"]);
        Assert.True(comparison.ExitCode == 0, comparison.Stderr);
        Assert.Equal(row.Metrics, Assert.Single(CampaignStore.Read(destination + "-linked")).Metrics);
        var reduced = await Run(["explore", plan, destination + "-compact", "--detail", "Summary"]);
        Assert.True(reduced.ExitCode == 0, reduced.Stderr);
        var compact = Assert.Single(CampaignStore.Read(destination + "-compact"));
        Assert.Equal(row.Metrics, compact.Metrics);
        Assert.Null(CampaignStore.ReadEvidence(destination + "-compact", 1)["trace"]);
        await File.AppendAllTextAsync(sample.RawPath, "tampered");
        var invalid = await Run(["explore", plan, destination + "-invalid"]);
        Assert.Equal(1, invalid.ExitCode);
        Assert.Contains("Empreinte OHLCV incorrecte", invalid.Stderr);
        Assert.False(Directory.Exists(destination + "-invalid"));
    }

    [Fact]
    public async Task ResolvedReplayAcceptsSyntheticEvidenceThenRejectsAlteredSource()
    {
        using var sample = new SyntheticData();
        var first = await Run(sample.Arguments());
        Assert.Equal(0, first.ExitCode);
        using var report = JsonDocument.Parse(first.Stdout);
        var root = report.RootElement;
        Assert.Single(root.GetProperty("resolvedEvidence").EnumerateArray());
        var replay = root.GetProperty("replay");
        Assert.Equal("ResolvedFlatOnly", replay.GetProperty("intraminuteStatusPolicy").GetString());
        Assert.Single(replay.GetProperty("resolvedInterruptions").EnumerateArray());
        Assert.Empty(replay.GetProperty("trades").EnumerateArray());

        var withManifest = await Run([.. sample.Arguments(), "--manifest", sample.ExperimentManifestPath]);
        Assert.Equal(0, withManifest.ExitCode);
        Assert.Equal(first.Stdout, withManifest.Stdout);
        var manifestBytes = await File.ReadAllBytesAsync(sample.ExperimentManifestPath);
        using var manifest = JsonDocument.Parse(manifestBytes);
        var manifestRoot = manifest.RootElement;
        Assert.Equal("qf.experiment.v1", manifestRoot.GetProperty("version").GetString());
        Assert.Equal("ichimoku-csv-v1-resolved", manifestRoot.GetProperty("experiment").GetString());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(withManifest.Stdout))).ToLowerInvariant(), manifestRoot.GetProperty("reportSha256").GetString());
        var roles = manifestRoot.GetProperty("inputs").EnumerateArray().Select(item => item.GetProperty("role").GetString()).ToArray();
        Assert.Equal(16, roles.Length);
        Assert.Contains("definition", roles);
        Assert.Contains("protocol", roles);
        string? AssemblyFile(string role) => Path.GetFileName(manifestRoot.GetProperty("inputs").EnumerateArray()
            .Single(item => item.GetProperty("role").GetString() == role).GetProperty("path").GetString());
        Assert.Equal("QuantForge.Console.dll", AssemblyFile("consoleAssembly"));
        Assert.Equal("QuantForge.Application.dll", AssemblyFile("applicationAssembly"));
        Assert.Contains("status:ESH2", roles);
        Assert.Contains("partitionManifest:ESH2", roles);
        Assert.Contains("normalized:ESH2", roles);
        Assert.Contains("raw:ESH2", roles);
        var existing = await Run([.. sample.Arguments(), "--manifest", sample.ExperimentManifestPath]);
        Assert.Equal(1, existing.ExitCode);
        Assert.Empty(existing.Stdout);
        Assert.Equal(manifestBytes, await File.ReadAllBytesAsync(sample.ExperimentManifestPath));

        await File.AppendAllTextAsync(sample.RawPath, "tampered");
        var second = await Run(sample.Arguments());
        Assert.Equal(1, second.ExitCode);
        Assert.Empty(second.Stdout);
        Assert.Contains("Empreinte OHLCV incorrecte", second.Stderr);
    }

    private sealed class SyntheticData : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "qf-cli-complete-" + Guid.NewGuid().ToString("N"));
        public string RawPath => Path.Combine(_root, "raw", "ESH2.csv");
        public string ExperimentManifestPath => Path.Combine(_root, "experiment.json");
        private string NormalRoot => Path.Combine(_root, "normalized");
        private string StatusRoot => Path.Combine(_root, "status");
        private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        private static string Stamp(DateTimeOffset value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        private static void Write(string path, string content) => File.WriteAllText(path, content, new UTF8Encoding(false));
        private void Json(string name, object value) => Write(Path.Combine(_root, name), JsonSerializer.Serialize(value));

        public SyntheticData()
        {
            Directory.CreateDirectory(Path.Combine(NormalRoot, "ESH2"));
            Directory.CreateDirectory(Path.Combine(_root, "raw"));
            Directory.CreateDirectory(StatusRoot);
            var start = new DateTimeOffset(2022, 1, 3, 20, 0, 0, TimeSpan.Zero);
            var next = start.AddDays(1);
            var sessions = new[] { start, next }.Select(open => new { openUtc = Stamp(open), closeUtc = Stamp(open.AddMinutes(61)), liquidationBarStartUtc = Stamp(open.AddMinutes(40)), scheduleKnownAtUtc = "2022-01-01T00:00:00Z" }).ToArray();
            var roll = new[] { new { contractId = "ESH2", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(61)), knownAtUtc = "2022-01-01T00:00:00Z" } };
            Json("sessions.json", sessions);
            Json("rolls.json", roll);
            Json("options.json", new { initialUsd = 50000, riskBudgetUsd = 100, esMarginUsd = 10000, mesMarginUsd = 1000, esRoundTripFeeUsd = 4, mesRoundTripFeeUsd = 1, exitSlippageTicks = 1, strategyZoneId = "UTC" });
            var raw = new List<string> { "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol" };
            var bars = new List<string> { "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume" };
            foreach (var open in new[] { start, next })
                for (var index = 0; index < 61; index++)
                {
                    var time = open.AddMinutes(index);
                    const string values = "100.000000000,100.250000000,99.750000000,100.000000000,10";
                    raw.Add($"{Stamp(time)[..^1]}.000000000Z,33,1,1,{values},ESH2");
                    bars.Add($"{Stamp(time)},{Stamp(time.AddMinutes(1))},{Stamp(time.AddMinutes(1))},{values}");
                }
            var rawText = string.Join("\r\n", raw) + "\r\n";
            var barsText = string.Join("\r\n", bars) + "\r\n";
            Write(RawPath, rawText);
            Write(Path.Combine(NormalRoot, "ESH2", "ohlcv-1m.csv"), barsText);
            Write(Path.Combine(_root, "bars.csv"), barsText);
            var manifest = new { format = "qf.ohlcv-csv.v1", instrument = "CME:ESH2", rootSymbol = "ES", rawSymbol = "ESH2", assetClass = "future", exchange = "CME", currency = "USD", priceUnit = "index_point", tickSize = "0.25", volumeUnit = "contracts", interval = "PT1M", source = "Databento", dataset = "GLBX.MDP3", publisherId = 1, instrumentId = "1", adjustment = "none", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(61)), availabilityAssumption = "bar_close_assumed_not_vendor_verified", sourceTimestamp = "minute_start_utc", sourceSha256 = Hash(rawText), normalizedSha256 = Hash(barsText), rowCount = 122, conversion = "normaliser-databento-es-v1" };
            Write(Path.Combine(NormalRoot, "ESH2", "manifest.json"), JsonSerializer.Serialize(manifest));
            var statuses = new List<string> { "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol" };
            foreach (var open in new[] { start, next })
            {
                var date = open.ToString("yyyy-MM-dd");
                statuses.Add($"{date}T20:00:00.000000001Z,{date}T20:00:00.000000000Z,18,1,1,7,1,0,Y,Y,~,ESH2");
                if (open == start)
                {
                    statuses.Add($"{date}T20:10:10.000000001Z,{date}T20:10:10.000000000Z,18,1,1,1,3,0,N,Y,~,ESH2");
                    statuses.Add($"{date}T20:10:20.000000001Z,{date}T20:10:20.000000000Z,18,1,1,7,3,0,Y,Y,~,ESH2");
                }
                statuses.Add($"{date}T21:01:00.000000001Z,{date}T21:01:00.000000000Z,18,1,1,12,1,0,N,Y,~,ESH2");
            }
            var statusText = string.Join("\r\n", statuses) + "\r\n";
            Write(Path.Combine(StatusRoot, "ESH2.csv"), statusText);
            Json("status.json", new { source = "Databento GLBX.MDP3", statusCoverageAssumption = "AssumedCompleteStatusFeed", segments = new[] { new { contractId = "ESH2", instrumentId = "1", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(62)), statusSha256 = Hash(statusText) } } });
        }

        public string[] Arguments()
        {
            var args = Inputs();
            var definition = SyntheticDefinition.Write(_root, "Ichimoku", "Resolved", args[1], new
            {
                data = args[2], sessions = args[3], rolls = args[4], statusDirectory = args[5],
                statusManifest = args[6], coverageAssumption = args[7], normalizedDirectory = args[8], rawDirectory = args[9]
            }, "docs/protocoles/ichimoku/protocole-ichimoku-parite.md");
            return ["experiment-run", definition];
        }

        public string[] Inputs() => ["ichimoku-csv-v1-resolved", Path.Combine(_root, "options.json"), Path.Combine(_root, "bars.csv"), Path.Combine(_root, "sessions.json"), Path.Combine(_root, "rolls.json"), StatusRoot, Path.Combine(_root, "status.json"), "AssumedCompleteSourceNoTrades", NormalRoot, Path.Combine(_root, "raw")];
        public void Dispose() => Directory.Delete(_root, recursive: true);
    }
}
