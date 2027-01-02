using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class ParallelExplorationTests : IDisposable
{
    private readonly TemporaryWorkspace _temp = new("quantforge-parallel-");
    private const string Demo = "configs/examples/orb/orb-grid-demo.json";

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task ResumeAfterOneBatchPreservesBothStreamsAndGlobalReplayOrdinal()
    {
        var grid = JsonNode.Parse(File.ReadAllText(Path.Combine(FindRoot(), Demo)))!;
        grid["triggerTicks"] = JsonSerializer.SerializeToNode(Enumerable.Range(1, 23));
        grid["includeTrace"] = false;
        var path = _temp.PathFor("grid.json");
        await File.WriteAllTextAsync(path, grid.ToJsonString());
        var reference = await Run("explore", path, _temp.PathFor("reference"));
        Assert.True(reference.ExitCode == 0, reference.Stderr);
        var journal = _temp.PathFor("journal");
        var destination = _temp.PathFor("resumed");
        string[] args = ["explore", path, destination, "--checkpoint", journal, "--progress"];
        var pause = await Run([.. args, "--workers", "4", "--pause-after", "1"]);
        Assert.Equal(3, pause.ExitCode);
        Assert.Contains("64/69", pause.Stderr);
        Assert.False(Directory.Exists(destination));
        Assert.Equal(1, (await Run([.. args, "--detail", "Full"])).ExitCode);
        var resume = await Run([.. args, "--workers", "2"]);
        Assert.True(resume.ExitCode == 0, resume.Stderr);
        var result = JsonElement.Parse(resume.Stdout);
        var stats = result.GetProperty("diagnostics").GetProperty("execution");
        Assert.Equal(64, stats.GetProperty("reused").GetInt64());
        Assert.Equal(5, stats.GetProperty("computed").GetInt64());
        Assert.Equal(2, Directory.GetFiles(Path.Combine(journal, "attempts")).Length);
        var insufficient = await Run("explore", path, _temp.PathFor("copy"), "--checkpoint", journal, "--memory-mib", "18");
        Assert.Equal(1, insufficient.ExitCode);
        Assert.False(Directory.Exists(_temp.PathFor("copy")));
        foreach (var key in new[] { "rowsSha256", "evidenceSha256" })
            Assert.Equal(JsonElement.Parse(reference.Stdout).GetProperty("summary").GetProperty(key).GetString(),
                result.GetProperty("summary").GetProperty(key).GetString());
        Assert.Equal(69, CampaignStore.Read(destination).Count());
        var replay = await Run("campaign-replay", destination, "68", _temp.PathFor("audit"));
        Assert.True(replay.ExitCode == 0, replay.Stderr);

        var altered = _temp.PathFor("altered");
        await File.AppendAllTextAsync(path, " ");
        var changed = await Run("explore", path, altered, "--checkpoint", journal);
        Assert.Equal(1, changed.ExitCode);
        Assert.False(Directory.Exists(altered));
    }

    [Fact]
    public async Task OversizedFullTracesSurviveDiskBufferAndLeaveNoTemporaryFiles()
    {
        var grid = JsonNode.Parse(File.ReadAllText(Path.Combine(FindRoot(), Demo)))!;
        var seed = File.ReadAllLines(Path.Combine(FindRoot(), grid["data"]!.GetValue<string>()));
        var sessions = seed.Skip(1).GroupBy(row => row[..10]).ToArray();
        var history = _temp.PathFor("history.csv");
        // Répéter les séances fictives avec de nouvelles dates pour dépasser même un tampon non partagé.
        using (var csv = new StreamWriter(history))
        {
            csv.WriteLine(seed[0]);
            var date = new DateOnly(2012, 1, 2);
            for (var cycle = 0; cycle < 32; cycle++)
            foreach (var session in sessions)
            {
                foreach (var row in session) csv.WriteLine(FormattableString.Invariant($"{date:yyyy-MM-dd}{row[10..]}"));
                date = date.AddDays(date.DayOfWeek == DayOfWeek.Friday ? 3 : 1);
            }
        }
        grid["data"] = history;
        grid["triggerTicks"] = new JsonArray(1, 2);
        grid["minimumRelativeVolume"] = new JsonArray(1);
        var plan = _temp.PathFor("plan.json");
        await File.WriteAllTextAsync(plan, grid.ToJsonString());

        var temporary = Directory.CreateDirectory(_temp.PathFor("temporary")).FullName;
        var reference = await Run("explore", plan, _temp.PathFor("reference"), "--detail", "Full", "--buffer-mib", "32");
        Assert.True(reference.ExitCode == 0, reference.Stderr);
        var destination = _temp.PathFor("published");
        var buffered = await RunWithTempDirectory(temporary, "explore", plan, destination,
            "--detail", "Full", "--workers", "2", "--buffer-mib", "1");
        Assert.True(buffered.ExitCode == 0, buffered.Stderr);
        static long Spilled(string output) => JsonElement.Parse(output).GetProperty("diagnostics")
            .GetProperty("execution").GetProperty("spilledResults").GetInt64();
        Assert.Equal(0, Spilled(reference.Stdout));
        Assert.Equal(2, Spilled(buffered.Stdout));
        foreach (var key in new[] { "rowsSha256", "evidenceSha256" })
            Assert.Equal(JsonElement.Parse(reference.Stdout).GetProperty("summary").GetProperty(key).GetString(),
                JsonElement.Parse(buffered.Stdout).GetProperty("summary").GetProperty(key).GetString());
        Assert.Equal(2, CampaignStore.Read(destination).Count());
        Assert.Empty(Directory.EnumerateDirectories(temporary, "quantforge-results-*"));
    }

    [Fact]
    public async Task MemoryAdmissionReducesConcurrencyAndRejectsInsufficientBudget()
    {
        var reduced = await Run("explore", Demo, _temp.PathFor("reduced"), "--memory-mib", "96", "--workers", "8");
        Assert.True(reduced.ExitCode == 0, reduced.Stderr);
        Assert.Equal(1, JsonElement.Parse(reduced.Stdout).GetProperty("diagnostics").GetProperty("effectiveWorkers").GetInt32());
        var small = await Run("explore", Demo, _temp.PathFor("small"), "--memory-mib", "48");
        Assert.Equal(1, small.ExitCode);
        Assert.False(Directory.Exists(_temp.PathFor("small")));
    }

    [Theory]
    [InlineData("--workers", "0")]
    [InlineData("--workers", "2", "--workers", "4")]
    [InlineData("--pause-after", "1")]
    [InlineData("--buffer-mib", "1024")]
    public async Task RejectsInvalidSchedulingOptions(params string[] options)
    {
        var result = await Run(["explore", Demo, _temp.PathFor("failed"), .. options]);
        Assert.Equal(1, result.ExitCode);
        Assert.False(Directory.Exists(_temp.PathFor("failed")));
    }

    [Fact]
    public async Task RejectsFinalCampaignInsideJournal()
    {
        var path = _temp.PathFor("journal");
        var result = await Run("explore", Demo, Path.Combine(path, "batches"), "--checkpoint", path);
        Assert.Equal(1, result.ExitCode);
        Assert.False(Directory.Exists(path));
    }
}
