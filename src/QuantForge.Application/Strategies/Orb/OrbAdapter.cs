using System.Text.Json;
using static QuantForge.Application.ExplorationSupport;
using QuantForge.Backtesting;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

namespace QuantForge.Application;

internal sealed class OrbAdapter : StrategyAdapter
{
    public override string Strategy => "ORB";
    public override string GridVersion => "qf.orb-grid.v1";
    public override string GridCommand => "explore-orb";
    public override IReadOnlyList<ExperimentMode> Modes { get; } =
    [
        new("Session", "simulate", "scenario"),
        new("Backtest", "backtest", "options", "data"),
        new("Replay2023", "replay-2023", "options", "universe", "directory"),
        new("Study2023", "study-2023", "options", "universe", "directory"),
        new("Compare2023", "compare-2023", "options", "universe", "directory", "plans")
    ];

    protected override void Validate(ExperimentRequest request, string stage)
    {
        if (request.Mode.Name == "Session" && stage != "Synthetic")
            throw new InvalidDataException("La séance ORB exige des données synthétiques.");
    }

    public override ExperimentManifestSession StartManifest(
        ExperimentRequest request, string protocol, ExperimentSourceSnapshot source) =>
        OrbManifest.Start(request, Json, protocol, source);

    public override ExperimentResult Run(ExperimentRequest request)
    {
        var settings = Load<OpeningRangeBreakoutSettings>(request.Config);
        switch (request.Mode.Name)
        {
            case "Compare2023":
                var comparison = EquityHistoricalReplay.Compare2023(
                    settings,
                    Load<BacktestOptions>(request["options"]),
                    Load<HistoricalUniverse>(request["universe"]),
                    Load<IntradayPlan[]>(request["plans"]),
                    (ticker, month) => AlpacaMonthlyCache.Read(request["directory"], ticker, month)
                );
                return new(comparison);

            case "Study2023":
                var study = AnnualEquityStudy.Run(
                    settings,
                    Load<BacktestOptions>(request["options"]),
                    Load<HistoricalUniverse>(request["universe"]),
                    (ticker, month) => AlpacaMonthlyCache.Read(request["directory"], ticker, month)
                );
                return new(study);

            case "Replay2023":
                var universe = Load<HistoricalUniverse>(request["universe"]);
                var annual = EquityHistoricalReplay.Run2023(
                    settings,
                    Load<BacktestOptions>(request["options"]),
                    universe,
                    (ticker, month) => AlpacaMonthlyCache.Read(request["directory"], ticker, month)
                );
                return new(new { universe, annual.Strategy, annual.Options,
                    annual.WarmupDays, annual.FinalUsd, annual.Metrics, annual.Sessions });

            case "Backtest":
                var run = ExperimentRunner.Backtest(settings, Load<BacktestOptions>(request["options"]), request["data"]);
                return new(run);

            case "Session":
                var report = EquitySessionReplay.Run(settings, Load<SyntheticDay>(request["scenario"]));
                return new(report);

            default:
                throw new InvalidOperationException("Expérience inconnue.");
        }
    }

    public override ExplorationCount Count(DefinitionGrid document)
    {
        var run = new ExplorationRun(new WorkerOptions());
        var (orb, _) = document.Expand<OrbGridPlan>(Expand);
        orb.Validate();
        run.Output(orb.Detail, orb.IncludeTrace, orb.IncludeSessions);
        return new("ORB", orb.Space?.Count ?? (long)orb.TriggerTicks.Length * orb.MinimumRelativeVolume.Length,
            orb.Space?.ExcludedCount ?? 0);
    }

    public override Task<ExplorationResult> Explore(DefinitionGrid document, string destination, ExplorationRun run) =>
        OrbExploration.Run(document, destination, run);

    private sealed record OrbAxes(
        string Version,
        string Definition,
        int[] TriggerTicks,
        decimal[] MinimumRelativeVolume,
        bool IncludeSessions = false,
        string? Detail = null
    );

    internal static OrbGridPlan Expand(JsonElement root, LoadedDefinition loaded)
    {
        var definition = loaded.Definition;
        if (definition is not { Mode: "Backtest", Stage: "Synthetic" })
            throw new InvalidDataException("La grille ORB exige un backtest synthétique.");
        var inputs = definition.Inputs;
        if (ParameterSpace.Matches(root))
        {
            var (space, sessions, detail) = ParameterSpace.Read(root, definition.Strategy);
            return new OrbGridPlan("qf.orb-grid.v1", definition.Protocol, definition.Config, inputs["options"],
                inputs["data"], space.Axes["triggerTicks"].Select(decimal.ToInt32).ToArray(),
                space.Axes["minimumRelativeVolume"], sessions, Detail: detail) { Space = space };
        }
        var axes = root.Deserialize<OrbAxes>(Json)!;
        return new OrbGridPlan("qf.orb-grid.v1", definition.Protocol, definition.Config, inputs["options"],
            inputs["data"], axes.TriggerTicks, axes.MinimumRelativeVolume, axes.IncludeSessions, Detail: axes.Detail);
    }
}
