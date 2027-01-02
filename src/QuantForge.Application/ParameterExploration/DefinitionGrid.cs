using System.Text.Json;
using QuantForge.Infrastructure;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

/// <summary>Le comptage et la simulation sélectionnent l'adaptateur sur le même document que l'expansion.</summary>
internal sealed record DefinitionGrid(
    string Path,
    ExperimentFileFingerprint File,
    StrategyAdapter Adapter,
    JsonElement Root,
    LoadedDefinition? Definition
) {
    public static DefinitionGrid Open(string path)
    {
        var file = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["plan"] = path }).Single();
        var root = Load<JsonElement>(file.Path);
        ExperimentFileManifest.Verify([file]);
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) ||
            version.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("Version du plan de grille absente.");

        var hasReference = root.TryGetProperty("definition", out var reference);
        if (version.GetString() is not ("qf.definition-grid.v1" or ParameterSpace.Version))
        {
            if (hasReference) throw new InvalidDataException("Version de grille incompatible avec une définition.");
            return new(path, file, StrategyRegistry.ForPlan(version.GetString()!), root, null);
        }
        if (!hasReference || reference.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(reference.GetString()))
            throw new InvalidDataException("Référence de définition absente.");
        var loaded = ExperimentDefinition.Read(reference.GetString()!);
        return new(path, file, loaded.Request.Adapter, root, loaded);
    }

    public (T Plan, ExperimentFileFingerprint[] Files) Expand<T>(Func<JsonElement, LoadedDefinition, T> expand)
        where T : class =>
        Definition is null
            ? (Root.Deserialize<T>(Json) ?? throw new JsonException("Plan absent."), [])
            : (expand(Root, Definition), [Definition.File]);
}
