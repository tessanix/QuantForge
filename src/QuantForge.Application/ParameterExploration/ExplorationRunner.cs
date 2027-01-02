using System.Text.Json.Serialization;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Application;

public sealed record ExplorationResult(
    string PlanId,
    CampaignSummary Summary,
    object Diagnostics,
    double PreparationMs,
    double SimulationMs,
    double TotalMs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? PreflightMs = null
);

public sealed record ExplorationCount(string Strategy, long Trials, long Excluded);

public static class ExplorationRunner
{
    /// <summary>Contrôle la structure et les axes sans accéder aux observations de marché.</summary>
    public static ExplorationCount Count(string path)
    {
        var document = DefinitionGrid.Open(path);
        return document.Adapter.Count(document);
    }

    public static bool Supports(string command) => StrategyRegistry.Grid(command) is not null;

    public static Task<ExplorationResult> RunAsync(string path, string destination, WorkerOptions options)
    {
        options.Validate();
        options.Cancellation.ThrowIfCancellationRequested();
        return new ExplorationRun(options).Execute(path, destination);
    }

    public static Task<ExplorationResult> ReplayAsync(
        string directory,
        string number,
        string destination,
        CancellationToken cancellation = default
    ) {
        cancellation.ThrowIfCancellationRequested();
        return ReplayTarget.Run(directory, number, destination, cancellation);
    }
}
