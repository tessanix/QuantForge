using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class ExplorationDetailTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("qf-detail-");

    private string Local(string name) => Path.Combine(_root.FullName, name);
    public void Dispose() => _root.Delete(recursive: true);

    private string Plan(string? detail = null)
    {
        var path = Local("plan.json");
        var plan = JsonNode.Parse(File.ReadAllText(Path.Combine(ConsoleTestRunner.FindRoot(),
            "configs/examples/orb/orb-grid-demo.json")))!.AsObject();
        plan.Remove("includeTrace");
        plan.Remove("includeSessions");
        if (detail is not null) plan["detail"] = detail;
        File.WriteAllText(path, plan.ToJsonString());
        return path;
    }

    [Fact]
    public async Task DefaultSummaryReplaysOneCandidateInFullAndTradesStoresOnlyClosures()
    {
        var plan = Plan();
        var summary = Local("summary");
        var trades = Local("trades");
        var full = Local("full");
        var original = await ConsoleTestRunner.Run("explore", plan, summary);
        Assert.True(original.ExitCode == 0, original.Stderr);
        var detailed = await ConsoleTestRunner.Run("explore", plan, trades, "--detail", "Trades");
        Assert.True(detailed.ExitCode == 0, detailed.Stderr);
        var replay = await ConsoleTestRunner.Run("campaign-replay", summary, "4", full);
        Assert.True(replay.ExitCode == 0, replay.Stderr);

        var first = CampaignStore.Read(summary).Single(r => r.Job == 4);
        var selected = Assert.Single(CampaignStore.Read(full));
        Assert.Equal("Summary", first.Detail);
        Assert.Equal("Full", selected.Detail);
        Assert.Equal(4L, selected.VerifiedJob);
        Assert.Equal(first.Id, selected.Id);
        Assert.Equal(JsonSerializer.Serialize(first.Metrics), JsonSerializer.Serialize(selected.Metrics));
        var compact = CampaignStore.ReadEvidence(summary, 4);
        var intermediate = CampaignStore.ReadEvidence(trades, 4);
        var complete = CampaignStore.ReadEvidence(full, 1);
        Assert.Null(compact["trace"]);
        Assert.Null(compact["transactions"]);
        Assert.Null(intermediate["trace"]);
        Assert.Equal("Trades", intermediate["detail"]!.GetValue<string>());
        var closures = intermediate["transactions"]!.AsArray();
        Assert.NotEmpty(closures);
        Assert.Equal(first.Metrics!.Trades, closures.Count);
        Assert.Equal(first.Metrics.NetUsd, closures.Sum(t => t!["netUsd"]!.GetValue<decimal>()));
        Assert.True(complete["replay"]!["metricsMatched"]!.GetValue<bool>());
        Assert.False(complete["replay"]!["traceChecked"]!.GetValue<bool>());
        Assert.NotNull(complete["trace"]);
        Assert.True(JsonNode.DeepEquals(compact["parameters"]!["trial"]!["key"], complete["parameters"]!["trial"]!["key"]));
        Assert.True(JsonNode.DeepEquals(compact["parameters"]!["trial"]!["key"], intermediate["parameters"]!["trial"]!["key"]));
        var next = await ConsoleTestRunner.Run("campaign-replay", full, "1", Local("again"));
        Assert.True(next.ExitCode == 0, next.Stderr);
        Assert.True(CampaignStore.ReadEvidence(Local("again"), 1)["replay"]!["traceChecked"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("bad-detail")]
    [InlineData("mixed-options")]
    public async Task InvalidOutputIsNeverPublished(string issue)
    {
        var plan = Plan(issue == "bad-detail" ? "Everything" : "Trades");
        if (issue == "mixed-options")
        {
            var json = JsonNode.Parse(File.ReadAllText(plan))!;
            json["includeTrace"] = false;
            File.WriteAllText(plan, json.ToJsonString());
        }
        var result = await ConsoleTestRunner.Run("explore", plan, Local("invalid"));
        Assert.Equal(1, result.ExitCode);
        Assert.False(Directory.Exists(Local("invalid")));
    }

    [Theory]
    [InlineData("plan")]
    [InlineData("metrics")]
    [InlineData("source")]
    [InlineData("protocol")]
    [InlineData("missing-trace-hash")]
    public async Task ChangedReferenceIsRejectedBeforePublication(string change)
    {
        var level = change switch { "metrics" => "Summary", "missing-trace-hash" => "Full", _ => "Trades" };
        var plan = Plan(level);
        var campaign = Local("reference");
        var created = await ConsoleTestRunner.Run("explore", plan, campaign);
        Assert.True(created.ExitCode == 0, created.Stderr);
        Assert.Equal(level, CampaignStore.Read(campaign).First().Detail);
        if (change == "plan") File.AppendAllText(plan, " ");
        else
        {
            // Recalculer le conteneur pour tester le contrôle sémantique au-delà de son empreinte.
            var rows = Path.Combine(campaign, "runs.jsonl.gz");
            string[] lines;
            using (var stream = new GZipStream(File.OpenRead(rows), CompressionMode.Decompress))
            using (var reader = new StreamReader(stream))
                lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var first = JsonNode.Parse(lines[0])!;
            if (change == "metrics") first["metrics"]!["netUsd"] = 9999m;
            else if (change == "protocol") first["protocolSha256"] = new string('b', 64);
            else if (change == "missing-trace-hash") first["reportSha256"] = null;
            else first["sourceSha256"] = new string('a', 64);
            lines[0] = first.ToJsonString();
            using (var stream = new GZipStream(File.Create(rows), CompressionMode.Compress))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                foreach (var line in lines) writer.WriteLine(line.TrimEnd('\r'));
            var manifest = Path.Combine(campaign, "campaign.json");
            var document = JsonNode.Parse(File.ReadAllText(manifest))!;
            document["rowsSha256"] = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(rows)));
            File.WriteAllText(manifest, document.ToJsonString());
        }
        var rejected = await ConsoleTestRunner.Run("campaign-replay", campaign, "1", Local("rejected"));
        Assert.Equal(1, rejected.ExitCode);
        if (change == "metrics") Assert.Contains("netUsd", rejected.Stderr);
        Assert.False(Directory.Exists(Local("rejected")));
    }
}
