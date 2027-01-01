using QuantForge.Infrastructure;

namespace QuantForge.Application;

internal sealed record ExperimentMode(string Name, string Command, params string[] Fields);

internal sealed record ExperimentRequest(
    StrategyAdapter Adapter,
    ExperimentMode Mode,
    string Config,
    IReadOnlyDictionary<string, string> Inputs
) {
    public string Command => Mode.Command;
    public string this[string name] => Inputs[name];

    // Ordre stable des entrées dans le justificatif de campagne.
    public string[] EvidenceArguments() => [Command, Config, .. Mode.Fields.Select(field => Inputs[field])];
}

internal sealed record ExperimentResult(object Report, bool Complete = true);

internal abstract class StrategyAdapter
{
    public abstract string Strategy { get; }
    public abstract string GridVersion { get; }
    public abstract string GridCommand { get; }
    public abstract IReadOnlyList<ExperimentMode> Modes { get; }
    public abstract ExperimentManifestSession StartManifest(
        ExperimentRequest request, string protocol, ExperimentSourceSnapshot source);
    public abstract ExperimentResult Run(ExperimentRequest request);
    public abstract ExplorationCount Count(DefinitionGrid document);
    public abstract Task<ExplorationResult> Explore(DefinitionGrid document, string destination, ExplorationRun run);

    protected abstract void Validate(ExperimentRequest request, string stage);

    public ExperimentRequest Bind(ExperimentDefinition definition)
    {
        var mode = Modes.SingleOrDefault(item => item.Name == definition.Mode)
            ?? throw new InvalidDataException("Mode incompatible avec la stratégie.");
        if (definition.Inputs.Count != mode.Fields.Length || mode.Fields.Any(name =>
            !definition.Inputs.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value)))
            throw new InvalidDataException($"Entrées attendues pour {Strategy}/{mode.Name} : {string.Join(", ", mode.Fields)}.");
        var request = new ExperimentRequest(this, mode, definition.Config, definition.Inputs);
        Validate(request, definition.Stage);
        return request;
    }
}

internal static class StrategyRegistry
{
    private static readonly StrategyAdapter[] _adapters = [new OrbAdapter(), new IctAdapter(), new IchimokuAdapter()];
    private static readonly Dictionary<string, StrategyAdapter> _strategies = _adapters.ToDictionary(a => a.Strategy);
    private static readonly Dictionary<string, StrategyAdapter> _grids = _adapters.ToDictionary(a => a.GridCommand);

    public static StrategyAdapter Strategy(string name) =>
        _strategies.GetValueOrDefault(name) ?? throw new InvalidDataException("Stratégie inconnue.");

    public static StrategyAdapter ForPlan(string version) =>
        _adapters.SingleOrDefault(adapter => adapter.GridVersion == version)
            ?? throw new InvalidDataException("Version de grille inconnue.");

    public static StrategyAdapter? Grid(string command) => _grids.GetValueOrDefault(command);
}
