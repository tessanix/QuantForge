using System.Text.Json;
using static QuantForge.Application.ExplorationSupport;
using QuantForge.Backtesting;
using QuantForge.Infrastructure;

namespace QuantForge.Application;

internal sealed class IchimokuAdapter : StrategyAdapter
{
    public override string Strategy => "Ichimoku";
    public override string GridVersion => "qf.ichimoku-grid.v1";
    public override string GridCommand => "explore-ichimoku";
    private static readonly string[] _calendar = ["data", "sessions", "rolls"];
    private static readonly string[] _diagnostic = [.. _calendar, "statusDirectory", "statusManifest", "coverageAssumption"];
    private static readonly string[] _proof = [.. _diagnostic, "normalizedDirectory", "rawDirectory"];
    private const string Coverage = "AssumedCompleteSourceNoTrades";

    public override IReadOnlyList<ExperimentMode> Modes { get; } =
    [
        new("Replay", "ichimoku-replay", "data"),
        new("Observed", "ichimoku-csv-observed", "data"),
        new("Calendar", "ichimoku-csv", _calendar),
        new("CalendarV1", "ichimoku-csv-v1", _calendar),
        new("Diagnostic", "ichimoku-csv-v1-diagnostic", _diagnostic),
        new("Provenance", "ichimoku-csv-v1-provenance", _proof),
        new("Resolved", "ichimoku-csv-v1-resolved", _proof),
        new("EqualEvents", "ichimoku-csv-v1-equal-events", _proof)
    ];

    protected override void Validate(ExperimentRequest request, string stage)
    {
        if (request.Inputs.TryGetValue("coverageAssumption", out var value) && value != Coverage)
            throw new InvalidDataException("Hypothèse de couverture incompatible.");
    }

    public override ExperimentManifestSession StartManifest(
        ExperimentRequest request, string protocol, ExperimentSourceSnapshot source) =>
        IchimokuManifest.Start(request, Json, protocol, source);

    public override ExperimentResult Run(ExperimentRequest request)
    {
        var config = Load<IchimokuReplayConfig>(request.Config);
        var input = IchimokuInput.Prepare(request);
        var rolls = input.Segments is null ? null : new FuturesRollSchedule(input.Segments);
        var report = IchimokuReplay.Run(input.Minutes, config.ToOptions(), rolls, input.Exploratory,
            input.Diagnostic, input.Diagnostic, input.Resolved);
        return new(input.Report(report));
    }

    public override ExplorationCount Count(DefinitionGrid document)
    {
        var run = new ExplorationRun(new WorkerOptions());
        var (ichimoku, _) = document.Expand<IchimokuGridPlan>(Expand);
        ichimoku.Request();
        run.Output(ichimoku.Detail, ichimoku.IncludeTrace, ichimoku.IncludeSessions);
        return new("Ichimoku", ichimoku.Space?.Count ?? ichimoku.Profiles.Length,
            ichimoku.Space?.ExcludedCount ?? 0);
    }

    public override Task<ExplorationResult> Explore(DefinitionGrid document, string destination, ExplorationRun run) =>
        IchimokuExploration.Run(document, destination, run);

    private sealed record IchimokuAxes(
        string Version,
        string Definition,
        IchimokuProfile[]? AdditionalProfiles = null,
        bool IncludeSessions = false,
        string? Detail = null
    );

    internal static IchimokuGridPlan Expand(JsonElement root, LoadedDefinition loaded)
    {
        var definition = loaded.Definition;
        var inputs = definition.Inputs;
        ParameterSpace? space = null;
        IchimokuProfile[] additional;
        bool sessions;
        string? detail;
        if (ParameterSpace.Matches(root))
        {
            (space, sessions, detail) = ParameterSpace.Read(root, definition.Strategy);
            additional = [];
        }
        else
        {
            var axes = root.Deserialize<IchimokuAxes>(Json)!;
            additional = axes.AdditionalProfiles ?? [];
            sessions = axes.IncludeSessions;
            detail = axes.Detail;
        }
        string? Optional(string name) => inputs.GetValueOrDefault(name);
        return new IchimokuGridPlan("qf.ichimoku-grid.v1", definition.Stage, definition.Protocol,
            loaded.Request.Command, inputs["data"], [new("base", definition.Config), .. additional],
            Optional("sessions"), Optional("rolls"), Optional("statusDirectory"), Optional("statusManifest"),
            Optional("coverageAssumption"), Optional("normalizedDirectory"), Optional("rawDirectory"),
            sessions, Detail: detail) { Space = space };
    }
}
