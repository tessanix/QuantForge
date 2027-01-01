using System.Text.Json;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class CampaignStageTests : IDisposable
{
    private readonly TemporaryWorkspace _temp = new("qf-campaign-stage-");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task CampaignRejectsPositionalArgumentsAndInvalidSessionStagesThenContinues()
    {
        const string session = "configs/examples/orb/experiment-session.json";
        var source = File.ReadAllText(Path.Combine(FindRoot(), session));
        var historical = _temp.PathFor("historical.json");
        var unspecified = _temp.PathFor("unspecified.json");
        File.WriteAllText(historical, source.Replace("Synthetic", "Historical"));
        File.WriteAllText(unspecified, source.Replace("Synthetic", "Unspecified"));
        var plan = _temp.PathFor("plan.jsonl");
        File.WriteAllLines(plan, [
            JsonSerializer.Serialize(new
            {
                id = "positional", stage = "Synthetic", protocol = "docs/protocoles/orb/historique-synthetique.md",
                arguments = new[] { "simulate", "configs/orb/strategyProfiles/orb-v1.json", "configs/examples/orb/session-demo.json" }
            }),
            JsonSerializer.Serialize(new { id = "wrong", definition = historical }),
            JsonSerializer.Serialize(new { id = "unknown", definition = unspecified }),
            JsonSerializer.Serialize(new { id = "session", definition = session })
        ]);

        var destination = _temp.PathFor("campaign");
        var result = await Run("campaign-run", plan, destination);
        Assert.Equal(1, result.ExitCode);
        var rows = CampaignStore.Read(destination).ToArray();
        Assert.Equal(4, rows.Length);
        Assert.All(rows.Take(3), row =>
        {
            Assert.Equal("Failed", row.Status);
            Assert.Null(row.Metrics);
        });
        Assert.Contains("arguments positionnels", rows[0].Error);
        Assert.Contains("synthétiques", rows[1].Error);
        Assert.Contains("nature", rows[2].Error);
        Assert.Equal("Complete", rows[3].Status);
        Assert.Equal("Synthetic", rows[3].Stage);
        Assert.Equal("Synthetic", CampaignStore.ReadEvidence(destination, 4)["manifest"]!["metadata"]!["stage"]!.GetValue<string>());
    }

    [Fact]
    public async Task MixedFolderUsesEachDeclaredStageAndChecksExplicitConflictsIndependently()
    {
        var (manifest, report) = await Generate("orb-demo");
        WritePair("a", manifest, report);
        // Le rapport reste fictif. Seules les déclarations à rapprocher sont variées.
        WritePair("b", manifest with { Metadata = new Dictionary<string, string> { ["stage"] = "Historical" } }, report);
        WritePair("c", manifest with { Metadata = null }, report);

        var destination = _temp.PathFor("campaign");
        var mixed = await Run("campaign-import", _temp.PathFor("input"), destination);
        Assert.True(mixed.ExitCode == 0, mixed.Stderr);
        var imported = CampaignStore.Read(destination).ToArray();
        Assert.Equal(["Synthetic", "Historical", "Unspecified"], imported.Select(row => row.Stage));
        Assert.All(imported, row => Assert.Equal("Complete", row.Status));

        var forced = _temp.PathFor("forced");
        var conflict = await Run("campaign-import", _temp.PathFor("input"), forced, "Historical");
        Assert.Equal(1, conflict.ExitCode);
        var rows = CampaignStore.Read(forced).ToArray();
        Assert.Equal(3, rows.Length);
        Assert.Equal("Failed", rows[0].Status);
        Assert.Null(rows[0].Metrics);
        Assert.Contains("incompatible", rows[0].Error);
        Assert.All(rows.Skip(1), row =>
        {
            Assert.Equal("Complete", row.Status);
            Assert.Equal("Historical", row.Stage);
        });
    }

    [Fact]
    public async Task SessionImportsCannotClaimHistoricalEvenWithoutStageMetadata()
    {
        var (manifest, report) = await Generate("session");
        WritePair("a", manifest with { Metadata = null }, report);
        WritePair("b", manifest with { Metadata = new Dictionary<string, string> { ["stage"] = "Historical" } }, report);
        WritePair("c", manifest with { Metadata = new Dictionary<string, string> { ["stage"] = "Live" } }, report);
        WritePair("d", manifest, report);
        var input = _temp.PathFor("input");
        var destination = _temp.PathFor("campaign");
        Assert.Equal(1, (await Run("campaign-import", input, destination, "Unspecified")).ExitCode);
        var rows = CampaignStore.Read(destination).ToArray();
        Assert.Equal(["Complete", "Failed", "Failed", "Complete"], rows.Select(row => row.Status));
        Assert.Equal("Synthetic", rows[0].Stage);
        Assert.Contains("synthétiques", rows[1].Error);
        Assert.Contains("inconnue", rows[2].Error);
        Assert.Equal("Synthetic", rows[3].Stage);

        var forced = _temp.PathFor("forced");
        Assert.Equal(1, (await Run("campaign-import", input, forced, "Historical")).ExitCode);
        Assert.All(CampaignStore.Read(forced), row => Assert.Equal("Failed", row.Status));
    }

    [Fact]
    public async Task ReadingOldConflictsWarnsOncePerJobAndPreservesOriginalRowsAndEvidence()
    {
        var (manifest, report) = await Generate("orb-demo");
        var metrics = Assert.Single(ReportMetrics.Read(manifest.Experiment, JsonElement.Parse(report)));
        async IAsyncEnumerable<CampaignJob> Jobs()
        {
            await Task.Yield();
            yield return new("bad", "Unspecified", "invalid", [], null, "error");
            yield return new("mixed", "Historical", manifest.Experiment, [metrics, metrics], manifest);
            yield return new("valid", "Synthetic", manifest.Experiment, [metrics], manifest);
        }

        var path = _temp.PathFor("old");
        await CampaignStore.WriteNew(path, Jobs());
        var read = await Run("campaign-read", path);
        Assert.Equal(0, read.ExitCode);
        Assert.Single(read.Stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("essai 2", read.Stderr);
        Assert.Contains("incompatible", read.Stderr);
        var lines = read.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.Equal("Historical", JsonElement.Parse(lines[1]).GetProperty("stage").GetString());
        var detail = await Run("campaign-detail", path, "2");
        Assert.Equal(0, detail.ExitCode);
        Assert.Contains("incompatible", detail.Stderr);
        var evidence = JsonElement.Parse(detail.Stdout);
        Assert.Equal("Historical", evidence.GetProperty("stage").GetString());
        Assert.Equal("Synthetic", evidence.GetProperty("manifest").GetProperty("metadata").GetProperty("stage").GetString());
        Assert.Equal(4, CampaignStore.Read(path).Count());
    }

    private async Task<(ExperimentManifestDocument Manifest, string Report)> Generate(string name)
    {
        var path = _temp.PathFor("original.json");
        var result = await Run("experiment-run", $"configs/examples/orb/experiment-{name}.json", "--manifest", path);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return (JsonSerializer.Deserialize<ExperimentManifestDocument>(File.ReadAllText(path), JsonSerializerOptions.Web)!,
            result.Stdout);
    }

    private void WritePair(string id, ExperimentManifestDocument manifest, string report)
    {
        var directory = Directory.CreateDirectory(_temp.PathFor("input"));
        var path = Path.Combine(directory.FullName, id);
        File.WriteAllText(path + ".manifest.json", JsonSerializer.Serialize(manifest, JsonSerializerOptions.Web));
        File.WriteAllText(path + ".json", report);
    }
}
