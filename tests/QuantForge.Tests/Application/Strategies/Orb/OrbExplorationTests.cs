using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class OrbExplorationTests
{
    private static JsonNode Plan() => JsonNode.Parse(File.ReadAllText(
        Path.Combine(ConsoleTestRunner.FindRoot(), "configs/examples/orb/orb-grid-demo.json")))!;

    [Fact]
    public async Task ReversingBothAxesPreservesTheEvaluationsAndCompactResults()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-reverse-");
        try
        {
            var path = Path.Combine(temp.FullName, "reversed.json");
            var first = Path.Combine(temp.FullName, "first");
            var second = Path.Combine(temp.FullName, "second");
            var plan = Plan();
            plan["triggerTicks"] = new JsonArray(3, 2, 1);
            plan["minimumRelativeVolume"] = JsonNode.Parse("[1.50,1.25,1.00]");
            plan["includeTrace"] = false;
            plan["includeSessions"] = false;
            File.WriteAllText(path, plan.ToJsonString());
            var original = await ConsoleTestRunner.Run("explore", "configs/examples/orb/orb-grid-demo.json", first);
            var reversed = await ConsoleTestRunner.Run("explore", path, second);
            Assert.True(original.ExitCode == 0, original.Stderr);
            Assert.True(reversed.ExitCode == 0, reversed.Stderr);
            var detailed = CampaignStore.Read(first).Reverse().ToArray();
            var compact = CampaignStore.Read(second).ToArray();
            Assert.Equal(9, compact.Length);
            for (var i = 0; i < compact.Length; i++)
            {
                var a = detailed[i];
                var b = compact[i];
                Assert.Equal(a.Id, b.Id);
                Assert.Equal(a.ConfigSha256, b.ConfigSha256);
                Assert.NotNull(a.ReportSha256);
                Assert.Null(b.ReportSha256);
                Assert.Equal(a.Metrics! with { Scenario = null }, b.Metrics! with { Scenario = null });
                Assert.True(JsonElement.DeepEquals(a.Metrics.Scenario!.Value, b.Metrics.Scenario!.Value));
                var before = CampaignStore.ReadEvidence(first, a.Job);
                var after = CampaignStore.ReadEvidence(second, b.Job);
                var previousKey = before["parameters"]!["trial"]!["key"]!;
                var nextKey = after["parameters"]!["trial"]!["key"]!;
                Assert.Equal(previousKey["evaluationId"]!.ToString(), nextKey["evaluationId"]!.ToString());
                Assert.NotEqual(previousKey["trialId"]!.ToString(), nextKey["trialId"]!.ToString());
                Assert.Equal(b.SourceSha256, after["manifest"]!["sourceIdentity"]!["sourceSha256"]!.ToString());
                Assert.Equal("qf.plan.v1", after["manifest"]!["version"]!.ToString());
                Assert.Null(after["trace"]);
                Assert.Null(after["parameters"]!["trial"]!["series"]);
            }
        }
        finally { temp.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("triggerTicks", "[]")]
    [InlineData("triggerTicks", "[0,2]")]
    [InlineData("minimumRelativeVolume", "[1,1.00]")]
    [InlineData("minimumRelativeVolume", "null")]
    [InlineData("lookbackSessions", "[10,14]")]
    public async Task InvalidAxesAreRejectedBeforeOpeningTheCsv(string name, string json)
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-axis-");
        try
        {
            var plan = Plan();
            plan[name] = JsonNode.Parse(json);
            plan["data"] = "missing-must-not-be-read.csv";
            var path = Path.Combine(temp.FullName, "invalid.json");
            var destination = Path.Combine(temp.FullName, "grid");
            File.WriteAllText(path, plan.ToJsonString());
            var result = await ConsoleTestRunner.Run("explore", path, destination);
            Assert.Equal(1, result.ExitCode);
            Assert.DoesNotContain("missing-must-not-be-read", result.Stderr);
            Assert.False(Directory.Exists(destination));
        }
        finally { temp.Delete(recursive: true); }
    }

    [Fact]
    public async Task MultipleBatchesKeepOrdinalOrderAndAccountForInactiveTrials()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-batches-");
        try
        {
            var plan = Plan();
            plan["triggerTicks"] = JsonSerializer.SerializeToNode(Enumerable.Range(10000, 65));
            plan["minimumRelativeVolume"] = new JsonArray(1);
            plan["includeTrace"] = false;
            plan["includeSessions"] = false;
            var path = Path.Combine(temp.FullName, "plan.json");
            var directory = Path.Combine(temp.FullName, "grid");
            File.WriteAllText(path, plan.ToJsonString());
            var result = await ConsoleTestRunner.Run("explore", path, directory);
            Assert.True(result.ExitCode == 0, result.Stderr);
            var rows = CampaignStore.Read(directory).ToArray();
            Assert.Equal(65, rows.Length);
            Assert.All(rows, row => Assert.Equal(0, row.Metrics!.Trades));
            Assert.Equal(65, rows.Select(row => row.ConfigSha256).Distinct().Count());
            var a = CampaignStore.ReadEvidence(directory, 64)["parameters"]!["trial"]!;
            var b = CampaignStore.ReadEvidence(directory, 65)["parameters"]!["trial"]!;
            Assert.NotEqual(a["batchId"]!.ToString(), b["batchId"]!.ToString());
            Assert.Equal(65, b["key"]!["ordinal"]!.GetValue<int>());
            Assert.Equal(64, b["tickIndex"]!.GetValue<int>());
        }
        finally { temp.Delete(recursive: true); }
    }
}
