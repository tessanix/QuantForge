using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctExplorationTests
{
    private static JsonObject Plan(IctTestScenario sample, bool allowMissingMinutes = false)
    {
        var settings = JsonNode.Parse(File.ReadAllText(sample.Config))!;
        settings["allowMissingMinutes"] = allowMissingMinutes;
        settings["riskLimits"]!["drawdownLimitEnabled"] = true;
        File.WriteAllText(sample.Config, settings.ToJsonString());
        var disabled = Path.ChangeExtension(sample.Config, "off.json");
        settings["riskLimits"]!["drawdownLimitEnabled"] = false;
        File.WriteAllText(disabled, settings.ToJsonString());
        return JsonSerializer.SerializeToNode(new
        {
            version = "qf.ict-grid.v1",
            protocol = sample.Protocol,
            stage = "Synthetic",
            blocks = new[]
            {
                new
                {
                    id = "sample", contract = "ESH3", data = sample.Data, sessions = sample.Sessions,
                    partitionManifest = sample.Partition, statusManifest = sample.StatusManifest,
                    statusDirectory = sample.StatusDirectory
                }
            },
            profiles = new[]
            {
                new { id = "22-on", settings = sample.Config },
                new { id = "22-off", settings = disabled }
            },
            includeTrace = true,
            includeSessions = true
        })!.AsObject();
    }

    private static async Task<ConsoleTestRunner.CommandResult> Explore(JsonObject plan, string destination)
    {
        var file = destination + ".json";
        await File.WriteAllTextAsync(file, plan.ToJsonString());
        return await ConsoleTestRunner.Run("explore", file, destination);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task BothProfilesPreserveTheIndividualTraceAndCompactMeasurements(bool gap, bool allowMissingMinutes)
    {
        using var sample = new IctTestScenario(gap);
        var plan = Plan(sample, allowMissingMinutes);
        var full = Path.ChangeExtension(sample.Config, "full");
        var compact = Path.ChangeExtension(sample.Config, "compact");
        var interrupted = gap && !allowMissingMinutes;
        var expectedExit = interrupted ? 1 : 0;
        var detailed = await Explore(plan, full);
        Assert.True(detailed.ExitCode == expectedExit && Directory.Exists(full), detailed.Stderr);
        plan["includeTrace"] = false;
        plan["includeSessions"] = false;
        var reduced = await Explore(plan, compact);
        Assert.True(reduced.ExitCode == expectedExit && Directory.Exists(compact), reduced.Stderr);
        var rows = CampaignStore.Read(full).ToArray();
        var summaries = CampaignStore.Read(compact).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(2, summaries.Length);
        var evaluations = new HashSet<string>();
        var preparations = new HashSet<string>();
        for (var i = 0; i < 2; i++)
        {
            var definition = sample.Definition(config: plan["profiles"]![i]!["settings"]!.GetValue<string>());
            var individual = await ConsoleTestRunner.Run("experiment-run", definition);
            Assert.True(individual.ExitCode == expectedExit, individual.Stderr);

            var row = rows[i];
            var summary = summaries[i];
            Assert.Equal(i == 0 ? "sample-22-on" : "sample-22-off", row.Id);
            Assert.Equal(i == 0, row.DrawdownLimitEnabled);
            Assert.Equal(22m, row.RiskBudgetUsd);
            Assert.Equal("Synthetic", row.Stage);
            Assert.Equal(interrupted ? "Incomplete" : "Complete", row.Status);
            var evidence = CampaignStore.ReadEvidence(full, row.Job);
            var metrics = IctReportAssertions.MatchIndividual(individual.Stdout, row, evidence);
            Assert.Equal(row.Status, summary.Status);
            Assert.Equal(row.Id, summary.Id);
            Assert.Equal(metrics with { Scenario = null }, summary.Metrics! with { Scenario = null });
            Assert.Null(summary.ReportSha256);
            var abbreviated = CampaignStore.ReadEvidence(compact, summary.Job);
            Assert.Null(abbreviated["trace"]);
            var trial = evidence["parameters"]!["trial"]!;
            var compactTrial = abbreviated["parameters"]!["trial"]!;
            Assert.Null(compactTrial["series"]);
            Assert.True(JsonNode.DeepEquals(trial["stop"], compactTrial["stop"]));
            var key = trial["key"]!;
            Assert.True(evaluations.Add(key["evaluationId"]!.GetValue<string>()));
            preparations.Add(key["preparationId"]!.GetValue<string>());
            Assert.Equal(key["evaluationId"]!.ToString(), compactTrial["key"]!["evaluationId"]!.ToString());
            if (interrupted)
            {
                Assert.Null(metrics.NetUsd);
                Assert.Null(metrics.FeesUsd);
                var stop = compactTrial["stop"]!;
                Assert.Equal("Frames", stop["stage"]!.GetValue<string>());
                Assert.Equal(DateTimeOffset.Parse("2023-01-29T23:01:00Z"), stop["lastProcessedUtc"]!.GetValue<DateTimeOffset>());
            }
            else
            {
                Assert.Null(trial["stop"]);
                Assert.Equal(5, trial["series"]!.AsArray().Count);
                Assert.Equal(365, metrics.ScheduledSlots);
                Assert.Equal(0m, metrics.NetUsd);
                Assert.Equal(0, metrics.Trades);
            }
        }
        Assert.Single(preparations);
    }

    [Fact]
    public async Task DistinctEntryThresholdsCrossBothProfilesWithoutReusingEvaluationIds()
    {
        using var sample = new IctTestScenario(gap: false);
        var plan = Plan(sample);
        plan["entries"] = JsonNode.Parse("""
            [
              {"id":"base","parameters":{"minimumAtrPoints":0.5}},
              {"id":"high","parameters":{"minimumAtrPoints":1.0}}
            ]
            """);
        var directory = Path.ChangeExtension(sample.Config, "thresholds");
        var result = await Explore(plan, directory);
        Assert.True(result.ExitCode == 0, result.Stderr);
        var rows = CampaignStore.Read(directory).ToArray();
        Assert.Equal(4, rows.Length);
        Assert.Equal(4, rows.Select(row => row.Id).Distinct().Count());
        Assert.Equal(2, rows.Count(row => row.DrawdownLimitEnabled == true));
        Assert.Equal(2, rows.Count(row => row.DrawdownLimitEnabled == false));
        var identities = rows.Select(row => CampaignStore.ReadEvidence(directory, row.Job)
            ["parameters"]!["trial"]!["key"]!["evaluationId"]!.GetValue<string>());
        Assert.Equal(4, identities.Distinct().Count());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidStatusOrAlteredPartitionPreventsPublication(bool incident)
    {
        using var sample = new IctTestScenario(gap: false, incident: incident);
        var plan = Plan(sample);
        if (!incident) File.AppendAllText(sample.Data, "\n");
        var directory = Path.ChangeExtension(sample.Config, "refused");
        var result = await Explore(plan, directory);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(incident ? "Interruption" : "Empreinte", result.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(directory));
    }

    [Theory]
    [InlineData("ratio")]
    [InlineData("duplicate-profile")]
    [InlineData("duplicate-settings")]
    [InlineData("mixed-gaps")]
    public async Task RejectsIncompatiblePlansBeforeSimulation(string problem)
    {
        using var sample = new IctTestScenario(gap: false);
        var plan = Plan(sample);
        var profiles = plan["profiles"]!;
        switch (problem)
        {
            case "ratio":
                plan["entries"] = JsonNode.Parse("""[{"id":"invalid","parameters":{"largeRewardRatio":2}}]""");
                break;
            case "duplicate-profile":
                profiles[1]!["id"] = profiles[0]!["id"]!.DeepClone();
                break;
            case "duplicate-settings":
                File.Copy(sample.Config, profiles[1]!["settings"]!.GetValue<string>(), overwrite: true);
                break;
            case "mixed-gaps":
                var settings = JsonNode.Parse(File.ReadAllText(sample.Config))!;
                settings["allowMissingMinutes"] = true;
                File.WriteAllText(sample.Config, settings.ToJsonString());
                break;
        }
        var directory = Path.ChangeExtension(sample.Config, "invalid");
        var result = await Explore(plan, directory);
        Assert.Equal(1, result.ExitCode);
        Assert.NotEmpty(result.Stderr);
        Assert.False(Directory.Exists(directory));
    }
}
