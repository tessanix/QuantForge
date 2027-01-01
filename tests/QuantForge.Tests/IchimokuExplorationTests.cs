using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuExplorationTests
{
    private static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed class Sample : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("quantforge-ichimoku-");
        public string PathFor(string name) => Path.Combine(_root.FullName, name);
        public void Dispose() => _root.Delete(recursive: true);

        public string Write(string name, object value)
        {
            var path = PathFor(name);
            File.WriteAllText(path, JsonSerializer.Serialize(value, _json));
            return path;
        }

        public JsonObject Plan(bool monitored)
        {
            var protocol = PathFor("protocol.md");
            File.WriteAllText(protocol, "Parité synthétique Ichimoku sur minutes ES fictives.");
            string Profile(int budget) => Write($"settings-{budget}.json", new
            {
                initialUsd = 50000, riskBudgetUsd = budget, esMarginUsd = 4000, mesMarginUsd = 400,
                esRoundTripFeeUsd = 4, mesRoundTripFeeUsd = 1, exitSlippageTicks = 0, strategyZoneId = "UTC",
                riskLimits = monitored ? new IchimokuRiskLimits(100, 200, 0.05m) : null
            });
            return JsonSerializer.SerializeToNode(new
            {
                version = "qf.ichimoku-grid.v1", stage = "Synthetic", protocol,
                command = "ichimoku-replay", data = PathFor("minutes.json"),
                profiles = new[] { new { id = "active", settings = Profile(50) }, new { id = "zero", settings = Profile(0) } },
                includeTrace = true, includeSessions = monitored
            })!.AsObject();
        }

        public Task<ConsoleTestRunner.CommandResult> Explore(JsonObject plan, string name) =>
            ConsoleTestRunner.Run("explore", Write(name + ".json", plan), PathFor(name));
    }

    // Les trois fins du même flux correspondent à la réservation, au remplissage puis à la liquidation.
    private static IEnumerable<IchimokuReplayMinute> Minutes(int afterSignal)
    {
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var signal = new DateTimeOffset(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
        var start = signal.AddMinutes(-78 * 15);
        var prior = new Candle(es, start.AddDays(-1), start, start, 100, 110, 90, 100, 1);
        for (var at = start; at <= signal.AddMinutes(afterSignal); at = at.AddMinutes(1))
        {
            var end = at.AddMinutes(1);
            var bar = at < signal ? new Candle(es, at, end, end, 100, 100.25m, 99.75m, 100, 1)
                : at == signal ? new Candle(es, at, end, end, 100, 101, 100, 101, 1)
                : new Candle(es, at, end, end, 101, 101, 100.5m, 101, 1);
            yield return new(bar, prior, signal.AddMinutes(2));
        }
    }

    [Fact]
    public async Task ParameterGridReplaysEffectiveIchimokuProfile()
    {
        using var sample = new Sample();
        var basis = sample.Plan(monitored: true);
        var definition = sample.Write("definition.json", new
        {
            version = "qf.definition.v1", strategy = "Ichimoku", mode = "Replay", stage = "Synthetic",
            protocol = basis["protocol"]!.GetValue<string>(),
            config = basis["profiles"]![0]!["settings"]!.GetValue<string>(),
            inputs = new { data = sample.Write("minutes.json", Minutes(2)) }
        });
        var path = sample.Write("axes.json", new
        {
            version = "qf.parameter-grid.v1", definition, detail = "Full",
            parameters = new { riskBudgetUsd = new[] { 50, 0 }, exitSlippageTicks = new[] { 0, 1 } }
        });
        var output = sample.PathFor("out");
        var result = await ConsoleTestRunner.Run("explore", path, output);
        Assert.True(result.ExitCode == 0, result.Stderr);
        var rows = CampaignStore.Read(output).ToArray();
        Assert.Equal(4, rows.Length);
        Assert.Equal(4, rows.Select(row => row.ConfigSha256).Distinct().Count());
        var replay = await ConsoleTestRunner.Run("campaign-replay", output, "4", sample.PathFor("replay"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
    }

    [Fact]
    public async Task InlineRiskProfilesSupplyMonitorAndRespectLockChoice()
    {
        using var sample = new Sample();
        var basis = sample.Plan(monitored: false);
        var definition = sample.Write("definition.json", new
        {
            version = "qf.definition.v1", strategy = "Ichimoku", mode = "Replay", stage = "Synthetic",
            protocol = basis["protocol"]!.GetValue<string>(),
            config = basis["profiles"]![0]!["settings"]!.GetValue<string>(),
            inputs = new { data = sample.Write("minutes.json", Minutes(2)) }
        });
        var enabled = new[] { true, false };
        var profile = new { id = "test", riskBudgetUsd = 35, dailyLossUsd = 80, weeklyLossUsd = 160, drawdownFraction = 0.05m };
        string Plan(object parameters) => sample.Write("grid.json", new
        {
            version = "qf.parameter-grid.v1", definition, includeSessions = true, parameters
        });
        async Task Reject(object parameters)
        {
            var result = await ConsoleTestRunner.Run("explore", Plan(parameters), sample.PathFor("invalid"));
            Assert.Equal(1, result.ExitCode);
            Assert.False(Directory.Exists(sample.PathFor("invalid")));
        }
        await Reject(new { drawdownLimitEnabled = enabled });
        await Reject(new { riskProfile = new[] { profile } });
        await Reject(new { riskProfile = new[] { profile, profile with { id = "copy" } }, drawdownLimitEnabled = enabled });
        await Reject(new { riskProfile = new[] { profile with { drawdownFraction = 0m } }, drawdownLimitEnabled = enabled });
        await Reject(new { riskProfile = new[] { profile }, drawdownLimitEnabled = enabled, riskBudgetUsd = new[] { 50 } });
        var path = Plan(new { riskProfile = new[] { profile }, drawdownLimitEnabled = enabled });
        var output = sample.PathFor("out");
        var result = await ConsoleTestRunner.Run("explore", path, output);
        Assert.True(result.ExitCode == 0, result.Stderr);
        var rows = CampaignStore.Read(output).ToArray();
        Assert.Equal(new bool?[] { true, false }, rows.Select(row => row.DrawdownLimitEnabled));
        Assert.All(rows, row => Assert.Equal(35m, row.RiskBudgetUsd));
        var replay = await ConsoleTestRunner.Run("campaign-replay", output, "2", sample.PathFor("check"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GridPreservesIndividualReportsAndCompactExposure(int afterSignal)
    {
        using var sample = new Sample();
        var plan = sample.Plan(monitored: true);
        var data = sample.Write("minutes.json", Minutes(afterSignal));
        var expectedExit = afterSignal == 2 ? 0 : 1;
        var detailed = await sample.Explore(plan, "full");
        Assert.True(detailed.ExitCode == expectedExit, detailed.Stderr);
        plan["includeTrace"] = false;
        plan["includeSessions"] = false;
        var compact = await sample.Explore(plan, "compact");
        Assert.True(compact.ExitCode == expectedExit, compact.Stderr);

        var rows = CampaignStore.Read(sample.PathFor("full")).ToArray();
        var summaries = CampaignStore.Read(sample.PathFor("compact")).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(2, summaries.Length);
        var preparations = new HashSet<string>();
        var evaluations = new HashSet<string>();
        for (var i = 0; i < rows.Length; i++)
        {
            var profile = plan["profiles"]![i]!;
            var settings = profile["settings"]!.GetValue<string>();
            var definition = SyntheticDefinition.Write(Path.GetDirectoryName(data)!, "Ichimoku", "Replay", settings,
                new { data }, plan["protocol"]!.GetValue<string>());
            var individual = await ConsoleTestRunner.Run("experiment-run", definition);
            Assert.True(individual.ExitCode == 0, individual.Stderr);
            var row = rows[i];
            var evidence = CampaignStore.ReadEvidence(sample.PathFor("full"), row.Job);
            var trace = Convert.FromBase64String(evidence["trace"]!.GetValue<string>());
            Assert.Equal(Encoding.UTF8.GetBytes(individual.Stdout), trace);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(trace)), row.ReportSha256);
            using var report = JsonDocument.Parse(individual.Stdout);
            var reference = Assert.Single(ReportMetrics.Read("ichimoku-replay", report.RootElement));
            Assert.Equal(profile["id"]!.GetValue<string>(), row.Id);
            Assert.Equal(reference, row.Metrics);
            Assert.Equal(reference, summaries[i].Metrics);
            Assert.Equal(row.Status, summaries[i].Status);
            Assert.Null(summaries[i].ReportSha256);
            var reduced = CampaignStore.ReadEvidence(sample.PathFor("compact"), summaries[i].Job);
            Assert.Null(reduced["trace"]);
            var trial = evidence["parameters"]!["trial"]!;
            var summary = reduced["parameters"]!["trial"]!;
            Assert.Equal(i, trial["profileIndex"]!.GetValue<int>());
            Assert.Null(summary["series"]);
            Assert.True(JsonNode.DeepEquals(trial["stop"], summary["stop"]));
            var key = trial["key"]!;
            preparations.Add(key["preparationId"]!.GetValue<string>());
            Assert.True(evaluations.Add(key["evaluationId"]!.GetValue<string>()));
            Assert.Equal(key["evaluationId"]!.ToString(), summary["key"]!["evaluationId"]!.ToString());
            if (i == 0 && afterSignal < 2)
            {
                Assert.Equal("Incomplete", row.Status);
                Assert.Null(reference.NetUsd);
                var remaining = summary["stop"]!["remaining"]!;
                Assert.Equal(1, remaining["reservations"]!.GetValue<int>());
                Assert.Equal(1 - afterSignal, remaining["pendingOrders"]!.GetValue<int>());
                Assert.Equal(afterSignal, remaining["openPositions"]!.GetValue<int>());
                Assert.True(remaining["reservedRiskUsd"]!.GetValue<decimal>() > 0);
            }
            else
            {
                Assert.Equal("Complete", row.Status);
                Assert.Null(trial["stop"]);
                var point = Assert.Single(trial["series"]!.AsArray())!;
                Assert.Equal(i == 0 ? 1 : 0, reference.Trades);
                Assert.Equal(reference.Trades, point["trades"]!.GetValue<int>());
                Assert.Equal(reference.NetUsd, point["closingEquityUsd"]!.GetValue<decimal>() - 50000m);
            }
        }
        Assert.Single(preparations);
    }

    [Fact]
    public async Task StrictCalendarRestartsTheRollScheduleAndLeavesUnobservedRiskMeasuresAbsent()
    {
        using var sample = new Sample();
        var plan = sample.Plan(monitored: false);
        var start = new DateTimeOffset(2023, 1, 3, 0, 0, 0, TimeSpan.Zero);
        var sessions = sample.Write("sessions.json", new EsReplaySession[]
        {
            new(start, start.AddMinutes(2), start.AddMinutes(1)),
            new(start.AddMinutes(3), start.AddMinutes(5), start.AddMinutes(4))
        });
        var rolls = sample.Write("rolls.json", new FuturesContractSegment[]
        {
            new("ESH3", start, start.AddMinutes(3), start),
            new("ESM3", start.AddMinutes(3), start.AddMinutes(5), start)
        });
        var data = sample.PathFor("bars.csv");
        File.WriteAllLines(data, [
            "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume",
            "2023-01-03T00:00:00Z,2023-01-03T00:01:00Z,2023-01-03T00:01:00Z,100,101,99,100,10",
            "2023-01-03T00:01:00Z,2023-01-03T00:02:00Z,2023-01-03T00:02:00Z,100,101,99,100,10",
            "2023-01-03T00:03:00Z,2023-01-03T00:04:00Z,2023-01-03T00:04:00Z,100,101,99,100,10",
            "2023-01-03T00:04:00Z,2023-01-03T00:05:00Z,2023-01-03T00:05:00Z,100,101,99,100,10"
        ]);
        plan["command"] = "ichimoku-csv-v1";
        plan["data"] = data;
        plan["sessions"] = sessions;
        plan["rolls"] = rolls;
        var run = await sample.Explore(plan, "strict");
        Assert.True(run.ExitCode == 0, run.Stderr);
        var rows = CampaignStore.Read(sample.PathFor("strict")).ToArray();
        Assert.Equal(2, rows.Length);
        foreach (var row in rows)
        {
            var settings = plan["profiles"]![(int)row.Job - 1]!["settings"]!.GetValue<string>();
            var definition = SyntheticDefinition.Write(Path.GetDirectoryName(data)!, "Ichimoku", "CalendarV1", settings,
                new { data, sessions, rolls }, plan["protocol"]!.GetValue<string>());
            var individual = await ConsoleTestRunner.Run("experiment-run", definition);
            Assert.True(individual.ExitCode == 0, individual.Stderr);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(individual.Stdout))), row.ReportSha256);
            var metrics = Assert.IsType<ReportMetrics>(row.Metrics);
            Assert.Equal("Strict / Provided", metrics.Variant);
            Assert.Null(metrics.Sessions);
            Assert.Null(metrics.MaxDrawdownUsd);
            Assert.Null(metrics.DrawdownTriggered);
            Assert.Null(row.DrawdownLimitEnabled);
        }
    }

    [Theory]
    [InlineData("sessions-without-monitor")]
    [InlineData("duplicate-profile")]
    [InlineData("missing-rolls")]
    [InlineData("unknown-command")]
    [InlineData("retired-calendar")]
    public async Task InvalidPlanCannotPublishACampaign(string issue)
    {
        using var sample = new Sample();
        var plan = sample.Plan(monitored: false);
        sample.Write("minutes.json", Minutes(2));
        switch (issue)
        {
            case "sessions-without-monitor": plan["includeSessions"] = true; break;
            case "duplicate-profile": plan["profiles"]![1]!["id"] = "active"; break;
            case "missing-rolls": plan["command"] = "ichimoku-csv"; break;
            case "retired-calendar":
                plan["command"] = "ichimoku-csv-unknown";
                plan["sessions"] = "sessions.json";
                break;
            case "unknown-command": plan["command"] = "simulate"; break;
        }
        var result = await sample.Explore(plan, "invalid");
        Assert.Equal(1, result.ExitCode);
        Assert.NotEmpty(result.Stderr);
        if (issue == "retired-calendar") Assert.Contains("Commande Ichimoku inconnue", result.Stderr);
        Assert.False(Directory.Exists(sample.PathFor("invalid")));
    }
}
