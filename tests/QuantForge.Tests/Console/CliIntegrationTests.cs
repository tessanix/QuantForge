using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class CliIntegrationTests
{
    [Fact]
    public async Task DemoBacktestPreservesCostsAndDrawdown()
    {
        var result = await Run("experiment-run", "configs/examples/orb/experiment-orb-demo.json");
        Assert.Equal(0, result.ExitCode);
        using var report = JsonDocument.Parse(result.Stdout);
        var metrics = report.RootElement.GetProperty("metrics");
        Assert.Equal(21, metrics.GetProperty("tradeCount").GetInt32());
        Assert.Equal(18.641832m, metrics.GetProperty("feesUsd").GetDecimal());
        Assert.Equal(21.168168m, metrics.GetProperty("netUsd").GetDecimal());
        Assert.Equal(22.141032m, metrics.GetProperty("maxDrawdownUsd").GetDecimal());
    }

    [Fact]
    public async Task CampaignIsolatesBadInputsAndPreservesOnlyRequestedTraces()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-campaign-");
        try
        {
            var path = Path.Combine(temp.FullName, "demo");
            var plan = Path.Combine(temp.FullName, "plan.jsonl");
            var badMinutes = Path.Combine(temp.FullName, "minutes.json");
            File.WriteAllText(badMinutes, "[null]");
            var badReplay = SyntheticDefinition.Write(temp.FullName, "Ichimoku", "Replay",
                "configs/ichimoku/strategyProfiles/ichimoku-synthetic.json", new { data = badMinutes });
            var network = SyntheticDefinition.Write(temp.FullName, "ORB", "fetch-bars",
                "configs/orb/strategyProfiles/orb-v1.json", new { });
            File.WriteAllLines(plan, [
                """{"id":"</script><script>alert(1)</script>","definition":"configs/examples/orb/experiment-session.json","keepTrace":true}""",
                JsonSerializer.Serialize(new { id = "network", definition = network }),
                """{"id":"invalid","id":"duplicate","definition":"configs/examples/orb/experiment-orb-demo.json"}""",
                JsonSerializer.Serialize(new { id = "ichimoku", definition = badReplay }),
                """{"id":"orb-base","definition":"configs/examples/orb/experiment-orb-demo.json"}"""
            ]);
            var result = await Run("campaign-run", plan, path + Path.DirectorySeparatorChar);
            Assert.Equal(1, result.ExitCode);
            using var summary = JsonDocument.Parse(result.Stdout);
            Assert.Equal(3, summary.RootElement.GetProperty("failed").GetInt32());
            var rows = CampaignStore.Read(path).ToArray();
            Assert.Equal(5, rows.Length);
            Assert.Equal(5.70m, rows[0].Metrics!.NetUsd);
            Assert.Equal(2, rows[0].Metrics!.Trades);
            Assert.Contains("Mode incompatible", rows[1].Error);
            Assert.Null(rows[2].Metrics);
            Assert.Contains("Ichimoku", rows[3].Error);
            Assert.Equal(20, rows[4].Metrics!.Sessions);
            Assert.True(rows[4].DrawdownLimitEnabled);
            Assert.DoesNotContain("</script><script>alert", File.ReadAllText(Path.Combine(path, "index.html")));
            using var stream = File.OpenRead(Path.Combine(path, "evidence.jsonl.gz"));
            using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
            using var first = JsonDocument.Parse(reader.ReadLine()!);
            var bytes = first.RootElement.GetProperty("trace").GetBytesFromBase64();
            Assert.Equal(rows[0].ReportSha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
            Assert.True(first.RootElement.GetProperty("parameters").TryGetProperty("config", out _));
            Assert.Equal("simulate", first.RootElement.GetProperty("arguments")[0].GetString());
            reader.ReadLine();
            reader.ReadLine();
            reader.ReadLine();
            using var last = JsonDocument.Parse(reader.ReadLine()!);
            Assert.Equal(64, last.RootElement.GetProperty("planLineSha256").GetString()!.Length);
            Assert.Equal(JsonValueKind.Null, last.RootElement.GetProperty("trace").ValueKind);
            var filtered = await Run("campaign-read", path, "orb");
            Assert.Equal(0, filtered.ExitCode);
            Assert.Equal(2, filtered.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
            var repeat = await Run("campaign-run", plan, path);
            Assert.Equal(1, repeat.ExitCode);
            Assert.Contains("existe", repeat.Stderr);
            Assert.Equal(rows, CampaignStore.Read(path).ToArray());
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task CampaignDetailRestoresSharedSourceInventory()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-detail-");
        try
        {
            var path = Path.Combine(temp.FullName, "demo");
            var plan = Path.Combine(temp.FullName, "plan.jsonl");
            File.WriteAllLines(plan, [
                """{"id":"session","definition":"configs/examples/orb/experiment-session.json"}""",
                """{"id":"orb-base","definition":"configs/examples/orb/experiment-orb-demo.json"}"""
            ]);
            var result = await Run("campaign-run", plan, path);
            Assert.Equal(0, result.ExitCode);
            var detail = await Run("campaign-detail", path, "2");
            Assert.Equal(0, detail.ExitCode);
            using var evidence = JsonDocument.Parse(detail.Stdout);
            var source = evidence.RootElement.GetProperty("manifest").GetProperty("sourceIdentity");
            Assert.True(source.GetProperty("files").GetArrayLength() > 0);
            Assert.Equal(CampaignStore.Read(path).Last().SourceSha256, source.GetProperty("sourceSha256").GetString());
            Assert.Throws<ArgumentOutOfRangeException>(() => CampaignStore.ReadEvidence(path, 3));
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task ImportChecksReportBytesAndDetectsDamageToEitherStream()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-import-");
        try
        {
            var path = Path.Combine(temp.FullName, "import");
            var manifest = Path.Combine(temp.FullName, "a.manifest.json");
            var original = await Run("experiment-run", "configs/examples/orb/experiment-session.json", "--manifest", manifest);
            Assert.Equal(0, original.ExitCode);
            File.WriteAllText(Path.Combine(temp.FullName, "a.json"), original.Stdout);
            File.Copy(manifest, Path.Combine(temp.FullName, "b.manifest.json"));
            File.WriteAllText(Path.Combine(temp.FullName, "b.json"), original.Stdout.Replace("5.70", "9.90"));
            File.Copy(manifest, Path.Combine(temp.FullName, "c.manifest.json"));
            var result = await Run("campaign-import", temp.FullName, path, "Synthetic");
            Assert.Equal(1, result.ExitCode);
            var rows = CampaignStore.Read(path).ToArray();
            Assert.Equal(3, rows.Length);
            Assert.Equal("Synthetic", rows[0].Stage);
            Assert.Equal(5.70m, rows[0].Metrics!.NetUsd);
            Assert.Contains("empreinte", rows[1].Error);
            Assert.Null(rows[1].Metrics);
            Assert.Equal("Failed", rows[2].Status);
            foreach (var name in new[] { "runs.jsonl.gz", "evidence.jsonl.gz" })
            {
                var file = Path.Combine(path, name);
                var saved = File.ReadAllBytes(file);
                File.AppendAllText(file, "!");
                var read = await Run("campaign-read", path);
                Assert.Equal(1, read.ExitCode);
                Assert.Empty(read.Stdout);
                File.WriteAllBytes(file, saved);
            }
            var summary = Path.Combine(path, "campaign.json");
            File.WriteAllText(summary, File.ReadAllText(summary).Replace("\"failed\": 2", "\"failed\": 0"));
            Assert.Throws<InvalidDataException>(() => CampaignStore.Read(path).ToArray());
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task ValidateAndSizeExamplesMatchTheDocumentedContract()
    {
        var validation = await Run("validate", "configs/orb/strategyProfiles/orb-v1.json");
        Assert.Equal(0, validation.ExitCode);
        Assert.Contains("valide", validation.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(validation.Stderr);

        var sizing = await Run("size", "configs/orb/strategyProfiles/orb-v1.json", "configs/examples/sizing-example.json");
        Assert.Equal(0, sizing.ExitCode);
        using var result = JsonDocument.Parse(sizing.Stdout);
        Assert.Equal(5, result.RootElement.GetProperty("shares").GetInt32());
        Assert.Equal(2.40m, result.RootElement.GetProperty("riskUsd").GetDecimal());
    }

    [Theory]
    [InlineData("Diagnostic")]
    [InlineData("Provenance")]
    [InlineData("Resolved")]
    [InlineData("EqualEvents")]
    public async Task DiagnosticsRejectMissingInputsAndUnknownCoverage(string mode)
    {
        var temp = Directory.CreateTempSubdirectory("qf-coverage-");
        try
        {
            var inputs = new Dictionary<string, string>
            {
                ["data"] = "bars.csv", ["sessions"] = "sessions.json", ["rolls"] = "rolls.json",
                ["statusDirectory"] = "status", ["statusManifest"] = "status.json"
            };
            if (mode != "Diagnostic")
            {
                inputs["normalizedDirectory"] = "normalized";
                inputs["rawDirectory"] = "raw";
            }
            foreach (var expected in new[] { "Entrées attendues", "couverture" })
            {
                var path = SyntheticDefinition.Write(temp.FullName, "Ichimoku", mode, "options.json", inputs);
                var result = await Run("experiment-run", path);
                Assert.Equal(1, result.ExitCode);
                Assert.Empty(result.Stdout);
                Assert.Contains(expected, result.Stderr);
                inputs["coverageAssumption"] = "Unknown";
            }
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task MissingConfigurationIsAnInputError()
    {
        var result = await Run("validate", Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.NotEmpty(result.Stderr);
    }

    [Fact]
    public async Task DiagnosticRejectsAlteredStatusEvidence()
    {
        var root = Path.Combine(Path.GetTempPath(), "quantforge-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var sessions = new[]
            {
                new { openUtc = "2022-01-03T19:00:00Z", closeUtc = "2022-01-03T21:00:00Z", liquidationBarStartUtc = "2022-01-03T20:40:00Z", scheduleKnownAtUtc = "2022-01-01T00:00:00Z" },
                new { openUtc = "2022-01-04T19:00:00Z", closeUtc = "2022-01-04T21:00:00Z", liquidationBarStartUtc = "2022-01-04T20:40:00Z", scheduleKnownAtUtc = "2022-01-01T00:00:00Z" }
            };
            var rolls = new[] { new { contractId = "ESH2", startUtc = "2022-01-03T19:00:00Z", endUtc = "2022-01-04T22:00:00Z", knownAtUtc = "2022-01-01T00:00:00Z" } };
            var status = new { source = "Databento GLBX.MDP3", statusCoverageAssumption = "AssumedCompleteStatusFeed", segments = new[] { new { contractId = "ESH2", instrumentId = "1", startUtc = "2022-01-03T19:00:00Z", endUtc = "2022-01-04T22:00:00Z", statusSha256 = new string('0', 64) } } };
            var sessionsPath = Path.Combine(root, "sessions.json");
            var rollsPath = Path.Combine(root, "rolls.json");
            var statusPath = Path.Combine(root, "status.json");
            await File.WriteAllTextAsync(sessionsPath, JsonSerializer.Serialize(sessions));
            await File.WriteAllTextAsync(rollsPath, JsonSerializer.Serialize(rolls));
            await File.WriteAllTextAsync(statusPath, JsonSerializer.Serialize(status));
            await File.WriteAllTextAsync(Path.Combine(root, "ESH2.csv"), "altered");
            var data = Path.Combine(root, "bars.csv");
            await File.WriteAllTextAsync(data, "");
            var definition = SyntheticDefinition.Write(root, "Ichimoku", "Diagnostic", "configs/ichimoku/strategyProfiles/ichimoku-synthetic.json",
                new { data, sessions = sessionsPath, rolls = rollsPath, statusDirectory = root,
                    statusManifest = statusPath, coverageAssumption = "AssumedCompleteSourceNoTrades" });
            var result = await Run("experiment-run", definition);
            Assert.Equal(1, result.ExitCode);
            Assert.Empty(result.Stdout);
            Assert.Contains("Empreinte de statut incompatible", result.Stderr);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Theory]
    [InlineData("not-a-command")]
    [InlineData("simulate", "config", "scenario")]
    [InlineData("backtest", "config", "options", "data")]
    [InlineData("ict-replay", "config", "bars", "sessions", "partition", "manifest", "status")]
    [InlineData("ichimoku-replay", "config", "data")]
    [InlineData("explore-orb", "plan", "destination")]
    [InlineData("explore-ict", "plan", "destination")]
    [InlineData("explore-ichimoku", "plan", "destination")]
    [InlineData("replay-march-2023", "orb", "options", "XYZ", "bars")]
    [InlineData("ichimoku-csv-unknown", "options", "bars", "sessions")]
    public async Task UnknownCommandReturnsUsageWithoutOutput(params string[] arguments)
    {
        var result = await Run(arguments);
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Usage", result.Stderr);
    }
}
