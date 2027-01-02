using System.Text.Json;
using QuantForge.Application;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class ConstrainedGridTests : IDisposable
{
    private readonly TemporaryWorkspace _temp = new("quantforge-constrained-");
    public void Dispose() => _temp.Dispose();

    private string Grid(
        string definition,
        object parameters,
        object? constraint = null,
        object? exclude = null
    ) {
        var path = _temp.PathFor("plan.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            version = "qf.parameter-grid.v1", definition, parameters, constraint, exclude
        }));
        return path;
    }

    private static string Definition(string name) => Path.Combine(FindRoot(), "configs/examples/orb", $"experiment-{name}.json");

    [Fact]
    public async Task OrbFiltersRiskPairsAndReplaysEffectiveSettings()
    {
        var plan = "configs/examples/orb/grid-constraints-demo.json";
        var preview = await Run("explore", plan, "--count");
        Assert.True(preview.ExitCode == 0, preview.Stderr);
        Assert.Equal(new ExplorationCount("ORB", 48, 16),
            JsonSerializer.Deserialize<ExplorationCount>(preview.Stdout, JsonSerializerOptions.Web));
        var result = await Run("explore", plan, _temp.PathFor("out"), "--workers", "2");
        Assert.True(result.ExitCode == 0, result.Stderr);
        var rows = CampaignStore.Read(_temp.PathFor("out")).ToArray();
        Assert.Equal(48, rows.Length);
        Assert.Equal(48, rows.Select(row => row.ConfigSha256).Distinct().Count());
        Assert.Equal(48, rows.Select(row => row.Id).Distinct().Count());
        foreach (var row in rows)
        {
            var scenario = row.Metrics!.Scenario!.Value;
            Assert.True(scenario.GetProperty("riskPerTradeEur").GetDecimal() <= scenario.GetProperty("maxOpenRiskEur").GetDecimal());
            Assert.Equal(row.DrawdownLimitEnabled, scenario.GetProperty("drawdownLimitEnabled").GetBoolean());
        }
        var config = CampaignStore.ReadEvidence(_temp.PathFor("out"), 48)["parameters"]!;
        Assert.Equal("Trailing", config["options"]!["exitMode"]!.GetValue<string>());
        Assert.Equal("StopPrice", config["options"]!["stopFill"]!.GetValue<string>());
        Assert.False(config["options"]!["drawdownLimitEnabled"]!.GetValue<bool>());
        Assert.Equal(10m, config["config"]!["riskPerTradeEur"]!.GetValue<decimal>());
        var replay = await Run("campaign-replay", _temp.PathFor("out"), "48", _temp.PathFor("check"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
    }

    [Fact]
    public async Task UnsortedRiskAxesExclusionsAndStrictComparisonPreserveOrder()
    {
        var plan = Grid(Definition("orb-demo"), new
        {
            triggerTicks = new[] { 1, 2 }, minimumRelativeVolume = new[] { 1 },
            riskPerTradeEur = new[] { 9, 3, 5 }, maxOpenRiskEur = new[] { 7, 3, 5 },
            drawdownLimitEnabled = new[] { false, true }, exitMode = new[] { "Close" }
        }, new { left = "riskPerTradeEur", @operator = "<", right = "maxOpenRiskEur" },
        new[] { new { triggerTicks = 1, minimumRelativeVolume = 1, riskPerTradeEur = 3, maxOpenRiskEur = 5,
            drawdownLimitEnabled = true, exitMode = "Close" } });
        Assert.Equal(new ExplorationCount("ORB", 11, 25), ExplorationRunner.Count(plan));
        var run = await Run("explore", plan, _temp.PathFor("out"));
        Assert.True(run.ExitCode == 0, run.Stderr);
        var expected = from tick in new[] { 1, 2 }
                       from risk in new[] { 9, 3, 5 }
                       from limit in new[] { 7, 3, 5 }
                       from enabled in new[] { false, true }
                       where risk < limit && !(tick == 1 && risk == 3 && limit == 5 && enabled)
                       select (tick, risk, limit, enabled);
        var actual = CampaignStore.Read(_temp.PathFor("out")).Select(row =>
        {
            var s = row.Metrics!.Scenario!.Value;
            return (s.GetProperty("triggerTicks").GetInt32(), s.GetProperty("riskPerTradeEur").GetInt32(),
                s.GetProperty("maxOpenRiskEur").GetInt32(), s.GetProperty("drawdownLimitEnabled").GetBoolean());
        });
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("exitMode", """["NearStopTarget1R"]""")]
    [InlineData("stopFill", """["anything"]""")]
    [InlineData("maxCandidates", "[1.5]")]
    [InlineData("riskPerTradeEur", "[3]")]
    [InlineData("slippageBps", "[10000]")]
    [InlineData("drawdownLimitEnabled", "[true,true]")]
    public void InvalidOrbOptionsAreRejected(string axis, string value)
    {
        var plan = Grid(Definition("orb-demo"), new Dictionary<string, object>
        {
            ["triggerTicks"] = new[] { 1 }, ["minimumRelativeVolume"] = new[] { 1 },
            [axis] = JsonSerializer.Deserialize<JsonElement>(value)
        });
        Assert.Throws<InvalidDataException>(() => ExplorationRunner.Count(plan));
    }

    [Theory]
    [InlineData("<", false)]
    [InlineData("<=", false)]
    [InlineData(">", false)]
    [InlineData(">=", false)]
    [InlineData("<", true)]
    [InlineData("<=", true)]
    [InlineData(">", true)]
    [InlineData(">=", true)]
    public async Task IctComparesAtrMultiplesAndReplaysAfterExclusion(string comparison, bool unsorted)
    {
        using var sample = new IctTestScenario(gap: false);
        int[] left = unsorted ? [4, 1] : [1, 4];
        int[] right = unsorted ? [2, 3, 1] : [1, 2, 3];
        bool Matches(int a, int b) => comparison switch
        {
            "<" => a < b,
            "<=" => a <= b,
            ">" => a > b,
            ">=" => a >= b,
            _ => throw new ArgumentOutOfRangeException(nameof(comparison))
        };
        var pairs = (from a in left from b in right where Matches(a, b) select (a, b)).ToArray();
        var plan = Grid(sample.Definition(), new { wickDistanceAtr = left, oppositeWickAtr = right },
            new { left = "wickDistanceAtr", @operator = comparison, right = "oppositeWickAtr" },
            new[] { new { wickDistanceAtr = pairs[0].a, oppositeWickAtr = pairs[0].b } });
        var expected = pairs.Skip(1).ToArray();
        Assert.Equal(new ExplorationCount("ICT", expected.Length, 6 - expected.Length), ExplorationRunner.Count(plan));
        var output = _temp.PathFor("out");
        var run = await Run("explore", plan, output);
        Assert.True(run.ExitCode == 0, run.Stderr);
        var actual = CampaignStore.Read(output).Select(row =>
        {
            var scenario = row.Metrics!.Scenario!.Value;
            return (scenario.GetProperty("wickDistanceAtr").GetInt32(), scenario.GetProperty("oppositeWickAtr").GetInt32());
        }).ToArray();
        Assert.Equal(expected, actual);
        var verified = _temp.PathFor("verified");
        var replay = await Run("campaign-replay", output, "1", verified);
        Assert.True(replay.ExitCode == 0, replay.Stderr);
        var proof = CampaignStore.ReadEvidence(verified, 1);
        Assert.Equal(1L, proof["parameters"]!["trial"]!["key"]!["ordinal"]!.GetValue<long>());
        var entry = proof["parameters"]!["entry"]!;
        Assert.Equal(expected[0], (entry["wickDistanceAtr"]!.GetValue<int>(), entry["oppositeWickAtr"]!.GetValue<int>()));
    }

    [Fact]
    public async Task IctKeepsBudgetsAndLimitsTogetherAcrossDrawdownModes()
    {
        using var sample = new IctTestScenario(gap: false);
        var definition = sample.Definition();
        var first = new { id = "a", riskBudgetUsd = 22, dailyLossUsd = 44, weeklyLossUsd = 88, drawdownFraction = 0.05m };
        var second = new { id = "b", riskBudgetUsd = 55, dailyLossUsd = 110, weeklyLossUsd = 220, drawdownFraction = 0.1m };
        var plan = Grid(definition, new
        {
            riskProfile = new[] { first, second }, drawdownLimitEnabled = new[] { true, false },
            exitSlippageTicks = new[] { 0, 2 }
        }, exclude: new[] { new { riskProfile = "a", drawdownLimitEnabled = false, exitSlippageTicks = 0 } });
        Assert.Equal(new ExplorationCount("ICT", 7, 1), ExplorationRunner.Count(plan));
        var run = await Run("explore", plan, _temp.PathFor("ict"));
        Assert.True(run.ExitCode == 0, run.Stderr);
        var rows = CampaignStore.Read(_temp.PathFor("ict")).ToArray();
        Assert.Equal(7, rows.Length);
        Assert.Equal(7, rows.Select(r => r.ConfigSha256).Distinct().Count());
        Assert.Equal(55m, rows[^1].RiskBudgetUsd);
        Assert.False(rows[^1].DrawdownLimitEnabled);
        var config = CampaignStore.ReadEvidence(_temp.PathFor("ict"), 7)["parameters"]!["config"]!;
        Assert.Equal(2, config["exitSlippageTicks"]!.GetValue<int>());
        Assert.Equal(110m, config["riskLimits"]!["dailyLossUsd"]!.GetValue<decimal>());
        Assert.Equal(220m, config["riskLimits"]!["weeklyLossUsd"]!.GetValue<decimal>());
        var replay = await Run("campaign-replay", _temp.PathFor("ict"), "7", _temp.PathFor("verified"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
    }
}
