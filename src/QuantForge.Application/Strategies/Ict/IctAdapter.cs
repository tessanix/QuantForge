using System.Text.Json;
using static QuantForge.Application.ExplorationSupport;
using QuantForge.Backtesting;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;

namespace QuantForge.Application;

internal sealed class IctAdapter : StrategyAdapter
{
    public override string Strategy => "ICT";
    public override string GridVersion => "qf.ict-grid.v1";
    public override string GridCommand => "explore-ict";
    public override IReadOnlyList<ExperimentMode> Modes { get; } =
    [
        new("Replay", "ict-replay", "data", "sessions", "partitionManifest", "statusManifest", "statusDirectory", "contract")
    ];

    protected override void Validate(ExperimentRequest request, string stage) => IctReplay.SelectContract(request["contract"]);

    private static IctBlock Block(ExperimentRequest request) =>
        new(request["contract"], request["contract"], request["data"], request["sessions"],
            request["partitionManifest"], request["statusManifest"], request["statusDirectory"]);

    public override ExperimentManifestSession StartManifest(
        ExperimentRequest request, string protocol, ExperimentSourceSnapshot source) =>
        IctReplay.StartManifest(request, protocol, source);

    public override ExperimentResult Run(ExperimentRequest request)
    {
        var settings = JsonSerializer.Deserialize<IctReplaySettings>(File.ReadAllText(request.Config), Json)
            ?? throw new JsonException("Configuration ICT absente.");
        var result = IctReplay.Run(Block(request), settings);
        return new(result, result.Complete);
    }

    public override ExplorationCount Count(DefinitionGrid document)
    {
        var run = new ExplorationRun(new WorkerOptions());
        var (ict, _) = document.Expand<IctGridPlan>(Expand);
        ict.Validate();
        run.Output(ict.Detail, ict.IncludeTrace, ict.IncludeSessions);
        var groups = (long)ict.Blocks.Length * ict.Profiles.Length;
        return new("ICT", checked(groups * (ict.Space?.Count ?? ict.Entries?.Length ?? 1)),
            groups * (ict.Space?.ExcludedCount ?? 0));
    }

    public override Task<ExplorationResult> Explore(DefinitionGrid document, string destination, ExplorationRun run) =>
        IctExploration.Run(document, destination, run);

    private sealed record IctAxes(
        string Version,
        string Definition,
        IctBlock[]? AdditionalBlocks = null,
        IctProfile[]? AdditionalProfiles = null,
        IctEntryVariant[]? Entries = null,
        bool IncludeSessions = false,
        string? Detail = null
    );

    internal static IctGridPlan Expand(JsonElement root, LoadedDefinition loaded)
    {
        var definition = loaded.Definition;
        if (ParameterSpace.Matches(root))
        {
            var (space, sessions, detail) = ParameterSpace.Read(root, definition.Strategy);
            return new IctGridPlan("qf.ict-grid.v1", definition.Protocol, definition.Stage, [Block(loaded.Request)],
                [new("base", definition.Config)], IncludeSessions: sessions, Detail: detail) { Space = space };
        }
        var axes = root.Deserialize<IctAxes>(Json)!;
        return new IctGridPlan("qf.ict-grid.v1", definition.Protocol, definition.Stage, [Block(loaded.Request), .. axes.AdditionalBlocks ?? []],
            [new("base", definition.Config), .. axes.AdditionalProfiles ?? []], axes.Entries,
            axes.IncludeSessions, Detail: axes.Detail);
    }
}
