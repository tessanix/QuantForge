using System.Globalization;
using static QuantForge.Application.ExplorationSupport;
using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Application;

internal static class OrbExploration
{

    public static async Task<ExplorationResult> Run(DefinitionGrid document, string destination, ExplorationRun run)
    {
        var clock = run.Clock;
        var path = document.Path;
        var initial = document.File;
        var (plan, definitions) = document.Expand<OrbGridPlan>(OrbAdapter.Expand);
        plan.Validate();
        var output = run.Output(plan.Detail, plan.IncludeTrace, plan.IncludeSessions);
        var source = ExperimentSourceIdentity.Capture(Directory.GetCurrentDirectory(), plan.Protocol);
        var inputs = ExperimentFileManifest.Capture(new Dictionary<string, string>
        {
            ["plan"] = path,
            ["protocol"] = plan.Protocol,
            ["baseConfig"] = plan.Strategy,
            ["options"] = plan.Options,
            ["data"] = plan.Data,
            ["coreAssembly"] = typeof(OpeningRangeBreakoutSettings).Assembly.Location,
            ["backtestingAssembly"] = typeof(EquityBacktestEngine).Assembly.Location,
            ["infrastructureAssembly"] = typeof(DemoCsv).Assembly.Location,
            ["applicationAssembly"] = typeof(ExperimentRunner).Assembly.Location,
            [HostAssembly.Role] = HostAssembly.Path
        }).Concat(definitions).ToArray();
        if (initial != inputs.Single(i => i.Role == "plan") ||
            source.Protocol != inputs.Single(i => i.Role == "protocol"))
            throw new InvalidDataException("Le plan ou son protocole a changé.");

        var grid = new OrbGrid(plan, Load<OpeningRangeBreakoutSettings>(plan.Strategy),
            Load<BacktestOptions>(plan.Options), inputs, source);
        using var execution = run.Start(grid.PlanId, grid.Count, "explore-orb", output,
            inputs, Verify);
        var preparation = clock.Elapsed;
        var manifest = new CampaignPlanManifest(grid.PlanId, inputs, source);
        var summary = await execution.Write(destination, Jobs());
        return new(grid.PlanId, summary, run.Diagnostics(),
            preparation.TotalMilliseconds, execution.SimulationMs, clock.Elapsed.TotalMilliseconds);

        void Verify()
        {
            ExperimentFileManifest.Verify(inputs);
            ExperimentSourceIdentity.Verify(source);
        }

        async IAsyncEnumerable<CampaignJob> Jobs()
        {
            foreach (var batch in grid.Batches(run.Selected))
            {
                await foreach (var job in execution.Run(grid.Engine, batch, output, (trial, result) =>
                {
                    return run.Publish(Project(grid, manifest, batch.BatchId, trial, result) with
                    {
                        Arguments = ["explore-orb", path],
                        Protocol = plan.Protocol
                    }, result);
                }))
                    yield return job;
            }
            execution.Complete();
        }
    }

    private static CampaignJob Project(
        OrbGrid grid,
        CampaignPlanManifest manifest,
        string batchId,
        Trial<EquityParameters> trial,
        TrialResult<BacktestReport> result
    ) {
        var config = trial.Parameters.Strategy;
        var options = trial.Parameters.Execution;
        var (tickIndex, volumeIndex) = grid.Coordinates(trial.Key.Ordinal);
        var id = FormattableString.Invariant($"orb-{config.TriggerTicks}-{config.MinimumRelativeVolume:G29}");
        var variant = FormattableString.Invariant($"Ticks {config.TriggerTicks} · RVOL ≥ {config.MinimumRelativeVolume:G29}");
        var scenario = JsonSerializer.SerializeToElement(new { config.TriggerTicks, config.MinimumRelativeVolume }, Json);
        if (grid.Extended)
        {
            id += FormattableString.Invariant($"-{trial.Key.Ordinal}");
            variant += FormattableString.Invariant($" · #{trial.Key.Ordinal}");
            scenario = JsonSerializer.SerializeToElement(grid.Scenario(trial.Key.Ordinal), Json);
        }
        var metrics = result.Metrics;
        ReportMetrics[] rows = metrics is null ? [] :
        [
            new ReportMetrics("ORB", variant, null,
                trial.Window.StartUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                trial.Window.EndExclusiveUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                metrics.Sessions, metrics.Trades, metrics.NetUsd, metrics.FeesUsd, metrics.MaxDrawdownUsd,
                null, metrics.DrawdownTriggered, result.Status == TrialStatus.Complete, result.Stop?.Reason)
                { Scenario = scenario }
        ];
        return new CampaignJob(id, "Synthetic", "explore-orb", rows, null,
            result.Status == TrialStatus.Failed ? result.Stop!.Reason : null)
        {
            PlanManifest = manifest,
            EffectiveConfigSha256 = grid.Extended ? Fingerprint(new { config, options }) : Fingerprint(config),
            Parameters = JsonSerializer.SerializeToElement(new
            {
                config, options,
                trial = new
                {
                    version = "qf.trial.v1", batchId, trial.Key, trial.Window, trial.Seed, tickIndex, volumeIndex,
                    economicId = grid.EconomicId(trial),
                    drawdownBasis = metrics?.DrawdownBasis?.ToString(), result.Stop, result.Series
                }
            }, Json),
            DrawdownLimitEnabled = options.DrawdownLimitEnabled,
            Trace = result.Trace is null ? null : SerializeTrace(result.Trace)
        };
    }
}
