using System.Diagnostics;
using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

internal static class IctExploration
{
    public static async Task<ExplorationResult> Run(DefinitionGrid document, string destination, ExplorationRun run)
    {
        var clock = run.Clock;
        var path = document.Path;
        var initial = document.File;
        var (plan, definitions) = document.Expand<IctGridPlan>(IctAdapter.Expand);
        plan.Validate();
        var output = run.Output(plan.Detail, plan.IncludeTrace, plan.IncludeSessions);
        var source = ExperimentSourceIdentity.Capture(Directory.GetCurrentDirectory(), plan.Protocol);
        var common = ExperimentFileManifest.Capture(new Dictionary<string, string>
        {
            ["plan"] = path,
            ["protocol"] = plan.Protocol,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(IctReplayEngine).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location,
            ["applicationAssembly"] = typeof(ExperimentRunner).Assembly.Location,
            [HostAssembly.Role] = HostAssembly.Path
        }).Concat(definitions).ToArray();
        if (initial != common.Single(i => i.Role == "plan") ||
            source.Protocol != common.Single(i => i.Role == "protocol"))
            throw new InvalidDataException("Le plan ou son protocole a changé.");

        var grid = new IctGrid(plan, source, common);
        using var execution = run.Start(grid.PlanId, grid.Count, "explore-ict", output,
            common.Concat(grid.Blocks.SelectMany(b => b.Inputs)).Concat(grid.Profiles.Select(p => p.File)), Verify);
        var preflight = clock.Elapsed;
        var preparation = new Stopwatch();
        var summary = await execution.Write(destination, Jobs());
        return new(grid.PlanId, summary, run.Diagnostics(),
            preparation.Elapsed.TotalMilliseconds, execution.SimulationMs, clock.Elapsed.TotalMilliseconds, preflight.TotalMilliseconds);

        void Verify()
        {
            ExperimentFileManifest.Verify(common);
            foreach (var block in grid.Blocks) ExperimentFileManifest.Verify(block.Inputs);
            foreach (var profile in grid.Profiles) ExperimentFileManifest.Verify([profile.File]);
            ExperimentSourceIdentity.Verify(source);
        }

        async IAsyncEnumerable<CampaignJob> Jobs()
        {
            var offset = (run.Selected ?? 1) - 1;
            var perBlock = (long)grid.Profiles.Length * grid.EntryCount;
            var blocks = run.Selected.HasValue ? [grid.Blocks[(int)(offset / perBlock)]] : grid.Blocks;
            foreach (var block in blocks)
            {
                preparation.Start();
                var input = block.Input;
                var engine = new PreparedIctBacktest(block.PreparationId, IctReplay.Instrument, input.Bars,
                    input.Sessions, input.Block.Contract, grid.Profiles[0].Settings.AllowMissingMinutes);
                preparation.Stop();
                foreach (var batch in Batches(grid.Trials(engine, offset, run.Selected), grid.PlanId, block.PreparationId))
                {
                    await foreach (var job in execution.Run(engine, batch, output, (trial, result) =>
                    {
                        var (profileIndex, entryIndex) = grid.Coordinates(trial.Key.Ordinal);
                        var profile = grid.Profiles[profileIndex];
                        var variant = grid.Entry(entryIndex);
                        var manifest = new CampaignPlanManifest(grid.PlanId,
                            [.. common, .. block.Inputs, profile.File], source);
                        var job = Project(input, trial, result);
                        if (plan.Space is { } space && job.Results.Count == 1)
                        {
                            var scenario = JsonSerializer.SerializeToElement(space.Scenario(space.Rank(entryIndex)), Json);
                            job = job with { Results = [job.Results[0] with { Scenario = scenario }] };
                        }
                        return run.Publish(job with
                        {
                            Id = grid.JobId(input.Block, profile, variant),
                            Stage = plan.Stage,
                            PlanManifest = manifest,
                            Arguments = ["explore-ict", path],
                            Protocol = plan.Protocol,
                            Parameters = JsonSerializer.SerializeToElement(new
                            {
                                config = trial.Parameters.Execution, entry = variant.Parameters,
                                trial = new
                                {
                                    version = "qf.trial.v1", batch.BatchId, trial.Key, trial.Window, trial.Seed,
                                    economicId = EconomicId(plan.Stage, trial.Key.EvaluationId, trial.Seed),
                                    blockId = input.Block.Id, profileIndex, entryIndex,
                                    drawdownBasis = result.Metrics?.DrawdownBasis?.ToString(), result.Stop, result.Series
                                }
                            }, Json)
                        }, result);
                    }))
                        yield return job;
                }
                offset = checked(offset + perBlock);
            }
            execution.Complete();
        }
    }

    private static CampaignJob Project(
        IctValidatedInput input,
        Trial<IctParameters> trial,
        TrialResult<IctReplayResult> result)
    {
        var complete = result.Status == TrialStatus.Complete;
        var stop = result.Stop;
        var execution = trial.Parameters.Execution;
        var metrics = result.Metrics;
        var end = complete ? trial.Window.EndExclusiveUtc : stop?.LastProcessedUtc;
        ReportMetrics[] rows = metrics is null ? [] :
        [
            new ReportMetrics("ICT", "Hypothetical", input.Block.Contract,
                JsonSerializer.SerializeToElement(trial.Window.StartUtc).GetString(),
                JsonSerializer.SerializeToElement(end).GetString(),
                metrics.Sessions, metrics.Trades, metrics.NetUsd, metrics.FeesUsd, metrics.MaxDrawdownUsd,
                metrics.ScheduledSlots > 0 ? (decimal?)metrics.ReadySlots / metrics.ScheduledSlots : null,
                metrics.DrawdownTriggered, complete, stop?.Reason)
            {
                ReadySlots = metrics.ReadySlots,
                ScheduledSlots = metrics.ScheduledSlots,
                Scenario = JsonSerializer.SerializeToElement(trial.Parameters.Entry, Json)
            }
        ];
        return new CampaignJob(input.Block.Id, "Unspecified", "explore-ict", rows, null,
            result.Status == TrialStatus.Failed ? stop!.Reason : null)
        {
            EffectiveConfigSha256 = Fingerprint(trial.Parameters),
            RiskBudgetUsd = execution.RiskBudgetUsd,
            DrawdownLimitEnabled = execution.RiskLimits.DrawdownLimitEnabled,
            Trace = result.Trace is null ? null : SerializeTrace(input.Report(result.Trace, stop))
        };
    }
}
