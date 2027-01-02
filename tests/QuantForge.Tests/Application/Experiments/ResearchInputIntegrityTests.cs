using System.Text.Json;
using QuantForge.Application;
using Xunit;

namespace QuantForge.Tests;

public sealed class ResearchInputIntegrityTests
{
    [Fact]
    public void DistributedPlansResolveTheirInputsWithoutPreviousCampaigns()
    {
        var root = ConsoleTestRunner.FindRoot();
        var plans = CheckPlans(root);
        Assert.True(plans.Definitions > 0, "Aucune définition distribuée.");
        Assert.True(plans.Grids > 0, "Aucune grille distribuée.");
        Assert.True(plans.Campaigns > 0, "Aucune campagne distribuée.");
    }

    [Theory]
    [InlineData("grid.json", """{"definition":"configs/missing.json"}""")]
    [InlineData("campaign.jsonl", """{"definition":"configs/missing.json"}""")]
    public void NestedPlanCannotReferToMissingDefinition(string name, string content)
    {
        using var workspace = new TemporaryWorkspace("qf-inputs-");
        var directory = Directory.CreateDirectory(workspace.PathFor("configs/examples/orb"));
        File.WriteAllText(Path.Combine(directory.FullName, name), content);
        var error = Assert.Throws<InvalidDataException>(() => CheckPlans(workspace.PathFor("")));
        Assert.Contains("configs/missing.json", error.Message);
    }

    private static (int Definitions, int Grids, int Campaigns) CheckPlans(string root)
    {
        var directory = Path.Combine(root, "configs");
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var definitions = 0;
        var grids = 0;
        var campaigns = 0;
        foreach (var path in Directory.EnumerateFiles(directory, "*.json", options))
        {
            var plan = JsonElement.Parse(File.ReadAllBytes(path));
            CheckReferences(plan, path, root);
            if (plan.ValueKind != JsonValueKind.Object || !plan.TryGetProperty("version", out var version)) continue;
            var schema = version.GetString();
            if (schema == "qf.definition.v1")
            {
                ExperimentDefinition.Load(path);
                definitions++;
            }
            else if (schema?.EndsWith("-grid.v1", StringComparison.Ordinal) == true)
            {
                grids++;
            }
        }

        foreach (var path in Directory.EnumerateFiles(directory, "*.jsonl", options))
        {
            var lines = File.ReadLines(path).Where(line => !string.IsNullOrWhiteSpace(line));
            var entries = 0;
            foreach (var line in lines)
            {
                var entry = JsonElement.Parse(line);
                var definition = entry.GetProperty("definition").GetString()!;
                CheckReferences(entry, path, root);
                ExperimentDefinition.Load(Path.Combine(root, definition));
                entries++;
            }
            Assert.True(entries > 0, path);
            campaigns++;
        }
        return (definitions, grids, campaigns);
    }

    private static void CheckReferences(JsonElement value, string plan, string root)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var field in value.EnumerateObject()) CheckReferences(field.Value, plan, root);
                break;
            case JsonValueKind.Array:
                foreach (var element in value.EnumerateArray()) CheckReferences(element, plan, root);
                break;
            case JsonValueKind.String:
                var name = value.GetString()!.Replace('\\', '/');
                if (string.IsNullOrWhiteSpace(name)) break;
                Assert.False(name.Equals("results", StringComparison.OrdinalIgnoreCase), plan);
                if (!name.Contains('/')) break;
                var fullPath = Path.GetFullPath(name, root);
                var relative = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
                var folder = relative.Split('/')[0];
                Assert.False(folder.Equals("results", StringComparison.OrdinalIgnoreCase), $"{plan} → {name}");
                var distributed = folder.Equals("configs", StringComparison.OrdinalIgnoreCase) ||
                    folder.Equals("docs", StringComparison.OrdinalIgnoreCase);
                if (distributed && !File.Exists(fullPath)) throw new InvalidDataException($"{plan} → {name}");
                break;
        }
    }
}
