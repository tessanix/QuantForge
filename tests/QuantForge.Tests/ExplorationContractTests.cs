using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class ExplorationContractTests
{
    private const string Grid = "configs/examples/orb/grid-parameters-demo.json";

    [Theory]
    [InlineData("--count", "--workers", "2")]
    [InlineData("--coun")]
    [InlineData("--workers", "4")]
    [InlineData("--count", "--progress")]
    public async Task MisplacedOptionsFailBeforeReadingThePlan(params string[] tail)
    {
        var result = await Run(["explore", "missing-plan.json", .. tail]);
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Usage", result.Stderr);
    }

    [Fact]
    public async Task CountReturnsOnlyAcceptedAndExcludedTrials()
    {
        var result = await Run("explore", "configs/examples/orb/grid-constraints-demo.json", "--count");
        Assert.True(result.ExitCode == 0, result.Stderr);
        var count = JsonElement.Parse(result.Stdout);
        Assert.Equal(48, count.GetProperty("trials").GetInt64());
        Assert.Equal(16, count.GetProperty("excluded").GetInt64());
        Assert.False(count.TryGetProperty("summary", out _));
    }

    [Fact]
    public async Task ExplicitDefaultsAndReplayPreserveEconomicsWithoutMergingAttempts()
    {
        using var temp = new TemporaryWorkspace("qf-economics-");
        var plan = JsonNode.Parse(File.ReadAllText(Path.Combine(FindRoot(), Grid)))!;
        var extended = temp.PathFor("extended.json");
        plan["parameters"]!["maxCandidates"] = new JsonArray(3);
        File.WriteAllText(extended, plan.ToJsonString());
        var first = temp.PathFor("base");
        var second = temp.PathFor("explicit");
        var original = await Run("explore", Grid, first);
        var explicitDefault = await Run("explore", extended, second, "--workers", "2");
        Assert.True(original.ExitCode == 0, original.Stderr);
        Assert.True(explicitDefault.ExitCode == 0, explicitDefault.Stderr);
        Assert.NotEqual(JsonElement.Parse(original.Stdout).GetProperty("planId").GetString(),
            JsonElement.Parse(explicitDefault.Stdout).GetProperty("planId").GetString());
        var a = CampaignStore.Read(first).ToArray();
        var b = CampaignStore.Read(second).ToArray();
        Assert.Equal(9, a.Length);
        Assert.Equal(9, a.Select(row => row.EconomicId).Distinct().Count());
        Assert.Equal(a.Select(row => row.EconomicId), b.Select(row => row.EconomicId));
        Assert.Equal(a.Select(row => row.ReportSha256), b.Select(row => row.ReportSha256));
        foreach (var row in b)
        {
            var trial = CampaignStore.ReadEvidence(second, row.Job)["parameters"]!["trial"]!;
            Assert.StartsWith("qf.economic.v1:", row.EconomicId);
            Assert.Equal(row.EconomicId, trial["economicId"]!.GetValue<string>());
            Assert.NotEqual(CampaignStore.ReadEvidence(first, row.Job)["parameters"]!["trial"]!["key"]!["trialId"]!.ToString(),
                trial["key"]!["trialId"]!.ToString());
        }

        var different = temp.PathFor("different");
        plan["parameters"]!["slippageBps"] = new JsonArray(123);
        var changed = temp.PathFor("changed.json");
        File.WriteAllText(changed, plan.ToJsonString());
        var run = await Run("explore", changed, different, "--detail", "Summary");
        Assert.True(run.ExitCode == 0, run.Stderr);
        var changedRows = CampaignStore.Read(different).ToArray();
        Assert.Empty(changedRows.Select(row => row.EconomicId).Intersect(a.Select(row => row.EconomicId)));
        var replay = temp.PathFor("replay");
        var result = await Run("campaign-replay", different, "4", replay);
        Assert.True(result.ExitCode == 0, result.Stderr);
        Assert.Equal(changedRows[3].EconomicId, Assert.Single(CampaignStore.Read(replay)).EconomicId);
    }
}
