using System.Text;
using System.Text.Json;
using QuantForge.Application;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class ExperimentDefinitionTests : IDisposable
{
    private const string Demo = "configs/examples/orb/experiment-orb-demo.json";
    private readonly TemporaryWorkspace _temp = new("qf-definition-");

    private static string DemoText() => File.ReadAllText(Path.Combine(FindRoot(), Demo));
    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task SingleAndMixedCampaignPreserveOriginalReport()
    {
        var original = ExperimentRunner.Backtest(
            JsonSerializer.Deserialize<QuantForge.Core.Strategies.OpeningRangeBreakoutSettings>(
                File.ReadAllText(Path.Combine(FindRoot(), "configs/orb/strategyProfiles/orb-v1.json")), JsonSerializerOptions.Web)!,
            JsonSerializer.Deserialize<QuantForge.Backtesting.BacktestOptions>(
                File.ReadAllText(Path.Combine(FindRoot(), "configs/examples/orb/backtest-demo.json")), JsonSerializerOptions.Web)!,
            Path.Combine(FindRoot(), "configs/examples/orb/history-demo.csv"));
        var expected = JsonSerializer.Serialize(original, new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { WriteIndented = true }) + Environment.NewLine;
        var manifest = _temp.PathFor("manifest.json");
        var result = await Run("experiment-run", Demo, "--manifest", manifest);
        Assert.True(result.ExitCode == 0, result.Stderr);
        Assert.Equal(expected, result.Stdout);
        using var report = JsonDocument.Parse(File.ReadAllText(manifest));
        Assert.Equal("Synthetic", report.RootElement.GetProperty("metadata").GetProperty("stage").GetString());
        var input = report.RootElement.GetProperty("inputs").EnumerateArray().Single(
            item => item.GetProperty("role").GetString() == "definition");
        Assert.Equal(Path.Combine(FindRoot(), Demo.Replace('/', Path.DirectorySeparatorChar)), input.GetProperty("path").GetString());
        Assert.Equal(1, (await Run("experiment-run", Demo, "--manifest", manifest)).ExitCode);

        var plan = _temp.PathFor("plan.jsonl");
        File.WriteAllLines(plan, [
            """{"id":"mixed","definition":"configs/examples/orb/experiment-orb-demo.json","arguments":["simulate"]}""",
            """{"id":"compact","definition":"configs/examples/orb/experiment-orb-demo.json"}""",
            File.ReadAllLines(Path.Combine(FindRoot(), "configs/examples/orb/campaign-definition-demo.jsonl"))[0]
        ]);
        var output = _temp.PathFor("campaign");
        Assert.Equal(1, (await Run("campaign-run", plan, output)).ExitCode);
        var rows = CampaignStore.Read(output).ToArray();
        Assert.Equal(3, rows.Length);
        Assert.Contains("arguments positionnels", rows[0].Error);
        Assert.Equal("Complete", rows[1].Status);
        Assert.Null(CampaignStore.ReadEvidence(output, 2)["trace"]);
        Assert.Equal("Synthetic", rows[2].Stage);
        Assert.Equal("Complete", rows[2].Status);
        Assert.Equal(rows[1].Metrics, rows[2].Metrics);
        Assert.Equal(Encoding.UTF8.GetBytes(expected),
            Convert.FromBase64String(CampaignStore.ReadEvidence(output, 3)["trace"]!.GetValue<string>()));
    }

    [Fact]
    public async Task AllOrbGridFormatsKeepIdentityAndRejectEditedDefinition()
    {
        var path = _temp.PathFor("base.json");
        File.WriteAllText(path, DemoText());
        var plan = _temp.PathFor("grid.json");
        File.WriteAllText(plan, File.ReadAllText(Path.Combine(FindRoot(), "configs/examples/orb/grid-definition-demo.json"))
            .Replace(JsonSerializer.Serialize(Demo), JsonSerializer.Serialize(path)));
        async Task<(string PlanId, string[] Traces)> Capture(string input, string folder, string workers)
        {
            var destination = _temp.PathFor(folder);
            var result = await Run("explore", input, destination, "--workers", workers);
            Assert.True(result.ExitCode == 0, result.Stderr);
            using var output = JsonDocument.Parse(result.Stdout);
            var rows = CampaignStore.Read(destination).ToArray();
            Assert.Equal(9, rows.Length);
            Assert.All(rows, row => Assert.Equal("Complete", row.Status));
            return (Assert.IsType<string>(output.RootElement.GetProperty("planId").GetString()),
                rows.Select(row => Assert.IsType<string>(row.ReportSha256)).ToArray());
        }

        var reference = await Capture("configs/examples/orb/orb-grid-demo.json", "old", "1");
        var linked = await Capture(plan, "new", "2");
        var generic = await Capture("configs/examples/orb/grid-parameters-demo.json", "parameters", "1");
        Assert.Equal(reference.PlanId, linked.PlanId);
        Assert.Equal(reference.PlanId, generic.PlanId);
        Assert.Equal(reference.Traces, linked.Traces);
        Assert.Equal(reference.Traces, generic.Traces);
        Assert.Equal(0, (await Run("campaign-replay", _temp.PathFor("new"), "4", _temp.PathFor("verified"))).ExitCode);
        File.AppendAllText(path, " ");
        Assert.Equal(1, (await Run("campaign-replay", _temp.PathFor("new"), "4", _temp.PathFor("invalid"))).ExitCode);
        Assert.False(Directory.Exists(_temp.PathFor("invalid")));
    }

    [Theory]
    [InlineData("qf.definition.v1", "qf.definition.v2")]
    [InlineData("Synthetic", "Prospective")]
    [InlineData("Backtest", "fetch-bars")]
    [InlineData("ORB", "ICT")]
    [InlineData("options", "missing")]
    [InlineData("\"data\":", "\"data\": \"x\", \"data\":")]
    [InlineData("\"mode\":", "\"unknown\": 1, \"mode\":")]
    public void InvalidDefinitionFailsBeforeSimulation(string oldValue, string newValue)
    {
        var file = _temp.PathFor("bad.json");
        File.WriteAllText(file, DemoText().Replace(oldValue, newValue));
        var error = Record.Exception(() => ExperimentDefinition.Load(file));
        Assert.True(error is JsonException or InvalidDataException, error?.ToString());
    }

    [Fact]
    public async Task LinkedIctGridReplaysSecondBlockAndRejectsDuplicateInputs()
    {
        using var first = new IctTestScenario(gap: false);
        using var second = new IctTestScenario(gap: false, contract: "ESM3");
        var definition = first.Definition();
        var plan = _temp.PathFor("linked.json");
        void WritePlan(IctTestScenario sample, string contract) =>
            File.WriteAllText(plan, JsonSerializer.Serialize(new
            {
                version = "qf.definition-grid.v1", definition, detail = "Full",
                additionalBlocks = new[] { new { id = "second", contract, data = sample.Data, sessions = sample.Sessions,
                    partitionManifest = sample.Partition, statusManifest = sample.StatusManifest,
                    statusDirectory = sample.StatusDirectory } }
            }));

        WritePlan(second, "ESM3");
        var grid = await Run("explore", plan, _temp.PathFor("grid"), "--workers", "2");
        Assert.True(grid.ExitCode == 0, grid.Stderr);
        var rows = CampaignStore.Read(_temp.PathFor("grid")).ToArray();
        Assert.Equal(new[] { "ESH3-base", "second-base" }, rows.Select(row => row.Id));
        Assert.All(rows, row => Assert.Equal("Complete", row.Status));
        var replay = await Run("campaign-replay", _temp.PathFor("grid"), "2", _temp.PathFor("replay"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
        var verified = Assert.Single(CampaignStore.Read(_temp.PathFor("replay")));
        Assert.Equal(rows[1].ReportSha256, verified.ReportSha256);
        Assert.Equal(2L, verified.VerifiedJob);

        WritePlan(first, "ESH3");
        var duplicate = await Run("explore", plan, _temp.PathFor("duplicate"));
        Assert.Equal(1, duplicate.ExitCode);
        Assert.Contains("répété", duplicate.Stderr);
        Assert.False(Directory.Exists(_temp.PathFor("duplicate")));
    }

    [Theory]
    [InlineData("qf.ict-grid.v1")]
    [InlineData("qf.ichimoku-grid.v1")]
    public async Task NativeGridCannotOverrideAnOrbDefinition(string version)
    {
        var plan = _temp.PathFor("wrong-adapter.json");
        File.WriteAllText(plan, JsonSerializer.Serialize(new
        {
            version, definition = Path.Combine(FindRoot(), Demo)
        }));
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            ExplorationRunner.RunAsync(plan,
                _temp.PathFor("invalid"), new WorkerOptions()));
        Assert.Contains("incompatible", error.Message);
        Assert.False(Directory.Exists(_temp.PathFor("invalid")));
    }

    [Fact]
    public async Task IctUsesSameBlockForIndividualAndGrid()
    {
        using var sample = new IctTestScenario(gap: false);
        var definition = sample.Definition();
        var individual = await Run("experiment-run", definition, "--manifest", sample.ExperimentManifest);
        Assert.True(individual.ExitCode == 0, individual.Stderr);
        var plan = _temp.PathFor("grid.json");
        File.WriteAllText(plan, JsonSerializer.Serialize(new { version = "qf.definition-grid.v1", definition, detail = "Full" }));
        var destination = _temp.PathFor("grid");
        var grid = await Run("explore", plan, destination);
        Assert.True(grid.ExitCode == 0, grid.Stderr);
        var row = Assert.Single(CampaignStore.Read(destination));
        Assert.Equal("Complete", row.Status);
        IctReportAssertions.MatchIndividual(individual.Stdout, row, CampaignStore.ReadEvidence(destination, row.Job));
        using var manifest = JsonDocument.Parse(File.ReadAllText(sample.ExperimentManifest));
        Assert.Equal(manifest.RootElement.GetProperty("reportSha256").GetString(), row.ReportSha256);
    }
}
