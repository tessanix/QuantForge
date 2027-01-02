using System.Text.Json;
using QuantForge.Application;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class ParameterSpaceTests : IDisposable
{
    private readonly TemporaryWorkspace _temp = new("qf-axes-");
    public void Dispose() => _temp.Dispose();

    private string Orb(string ticks, string volume, string exclude = "[]")
    {
        var definition = Path.Combine(FindRoot(), "configs/examples/orb/experiment-orb-demo.json");
        var path = _temp.PathFor("grid.json");
        File.WriteAllText(path, $$$"""
            {
              "version":"qf.parameter-grid.v1", "definition":{{{JsonSerializer.Serialize(definition)}}},
              "parameters":{"minimumRelativeVolume":{{{volume}}},"triggerTicks":{{{ticks}}}},
              "exclude":{{{exclude}}}, "detail":"Full"
            }
            """);
        return path;
    }

    [Fact]
    public async Task ResumePreservesDenseOrdinalsAcrossExcludedBatchBoundary()
    {
        var path = Orb("""{"start":1,"stop":67,"step":1}""", "[1]",
            """[{"triggerTicks":64,"minimumRelativeVolume":1}]""");
        string[] args = ["explore", path, _temp.PathFor("campaign"), "--checkpoint", _temp.PathFor("journal"), "--detail", "Summary"];
        var pause = await Run([.. args, "--pause-after", "1"]);
        Assert.True(pause.ExitCode == 3, pause.Stderr);
        var resumed = await Run([.. args, "--workers", "2"]);
        Assert.True(resumed.ExitCode == 0, resumed.Stderr);
        Assert.Equal(Enumerable.Range(1, 67).Where(i => i != 64).Select(i => $"orb-{i}-1"),
            CampaignStore.Read(_temp.PathFor("campaign")).Select(row => row.Id));
    }

    [Theory]
    [InlineData("examples/orb/orb-grid-demo.json", 9)]
    [InlineData("examples/orb/grid-definition-demo.json", 9)]
    [InlineData("ict/parameterGrids/ict-grid-long.json", 48)]
    [InlineData("ichimoku/parameterGrids/ichimoku-grid-es.json", 10)]
    public async Task PreviewExistingPlansWithoutReadingMarketData(string file, int expected)
    {
        var result = await Run("explore", "configs/" + file, "--count");
        Assert.True(result.ExitCode == 0, result.Stderr);
        using var preview = JsonDocument.Parse(result.Stdout);
        Assert.Equal(expected, preview.RootElement.GetProperty("trials").GetInt32());
    }

    [Fact]
    public void CountUsesAxisLengthsWithoutMaterializingTheProduct()
    {
        var path = Orb("""{"start":1,"stop":20000,"step":1}""", """{"start":0.1,"stop":1000,"step":0.1}""");
        Assert.Equal(new ExplorationCount("ORB", 200_000_000, 0), ExplorationRunner.Count(path));
    }

    [Theory]
    [InlineData("[]", "[1]")]
    [InlineData("[1.2]", "[1]")]
    [InlineData("[0]", "[1]")]
    [InlineData("[1]", "[1,1.00]")]
    [InlineData("[1]", "[-1]")]
    [InlineData("[1]", """{"start":1,"stop":2,"step":0}""")]
    [InlineData("[1]", """{"start":2,"stop":1,"step":1}""")]
    [InlineData("[1]", """{"start":1,"stop":2,"step":-1}""")]
    public void InvalidAxisFailsBeforeSimulation(string ticks, string volume) =>
        Assert.Throws<InvalidDataException>(() => ExplorationRunner.Count(Orb(ticks, volume)));

    [Theory]
    [InlineData("""[{"triggerTicks":1}]""")]
    [InlineData("""[{"triggerTicks":2,"minimumRelativeVolume":1}]""")]
    [InlineData("""[{"triggerTicks":1,"minimumRelativeVolume":1}]""")]
    [InlineData("""[{"triggerTicks":1,"minimumRelativeVolume":1},{"triggerTicks":1,"minimumRelativeVolume":1}]""")]
    public void RejectsIncompleteUnknownExhaustiveOrDuplicateExclusions(string exclude) =>
        Assert.Throws<InvalidDataException>(() => ExplorationRunner.Count(Orb("[1]", "[1]", exclude)));

    [Fact]
    public async Task ExclusionsPreserveOrderAndReplay()
    {
        var plan = Orb("[2,1]", """{"start":1,"stop":1.55,"step":0.25}""", """
            [{"triggerTicks":2,"minimumRelativeVolume":1.5},{"triggerTicks":2,"minimumRelativeVolume":1.25},
             {"triggerTicks":1,"minimumRelativeVolume":1}]
            """);
        var preview = await Run("explore", plan, "--count");
        Assert.True(preview.ExitCode == 0, preview.Stderr);
        Assert.Equal(new ExplorationCount("ORB", 3, 3),
            JsonSerializer.Deserialize<ExplorationCount>(preview.Stdout, JsonSerializerOptions.Web));
        var output = _temp.PathFor("out");
        var result = await Run("explore", plan, output, "--workers", "2");
        Assert.True(result.ExitCode == 0, result.Stderr);
        var rows = CampaignStore.Read(output).ToArray();
        Assert.Equal(new[] { "orb-2-1", "orb-1-1.25", "orb-1-1.5" }, rows.Select(row => row.Id));
        var replay = await Run("campaign-replay", output, "2", _temp.PathFor("replay"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
        Assert.Equal(rows[1].ReportSha256, Assert.Single(CampaignStore.Read(_temp.PathFor("replay"))).ReportSha256);
    }

    [Fact]
    public async Task IctUsesThreeIndependentAxesAndRejectsUnsupportedTargets()
    {
        using var sample = new IctTestScenario(gap: false);
        var definition = sample.Definition();
        var path = _temp.PathFor("grid.json");
        void Plan(object parameters) => File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            version = "qf.parameter-grid.v1", definition, parameters, detail = "Full"
        }));
        Plan(new { largeRewardRatio = new[] { 4 } });
        Assert.Throws<InvalidDataException>(() => ExplorationRunner.Count(path));
        Plan(new { minimumAtrPoints = new[] { 0, 1 }, wickDistanceAtr = new[] { 1, 2 }, oppositeWickAtr = new[] { 2, 3 } });
        Assert.Equal(8, ExplorationRunner.Count(path).Trials);
        var result = await Run("explore", path, _temp.PathFor("out"));
        Assert.True(result.ExitCode == 0, result.Stderr);
        Assert.Equal(8, CampaignStore.Read(_temp.PathFor("out")).Count());
        var replay = await Run("campaign-replay", _temp.PathFor("out"), "7", _temp.PathFor("verified"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
    }
}
