using QuantForge.Infrastructure;

namespace QuantForge.Application;

internal sealed record LoadedDefinition(
    ExperimentDefinition Definition,
    ExperimentFileFingerprint File,
    ExperimentRequest Request);

/// <summary>Une expérience locale avec ses entrées nommées et son protocole de recherche.</summary>
public sealed record ExperimentDefinition(
    string Version,
    string Strategy,
    string Mode,
    string Stage,
    string Protocol,
    string Config,
    IReadOnlyDictionary<string, string> Inputs
) {
    public static ExperimentDefinition Load(string path) => Read(path).Definition;

    internal static LoadedDefinition Read(string path)
    {
        var file = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["definition"] = path }).Single();
        var definition = ExplorationSupport.Load<ExperimentDefinition>(file.Path);
        if (definition.Version != "qf.definition.v1" || definition.Stage is not ("Synthetic" or "Historical") ||
            string.IsNullOrWhiteSpace(definition.Strategy) || string.IsNullOrWhiteSpace(definition.Protocol) ||
            string.IsNullOrWhiteSpace(definition.Config) || definition.Inputs is null)
            throw new InvalidDataException("Version, nature, protocole, configuration ou entrées invalides.");

        var request = StrategyRegistry.Strategy(definition.Strategy).Bind(definition);
        ExperimentFileManifest.Verify([file]);
        return new(definition, file, request);
    }
}
