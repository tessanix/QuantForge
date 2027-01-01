using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

internal static class IchimokuExploration
{
    public static async Task<ExplorationResult> Run(DefinitionGrid document, string destination, ExplorationRun run)
    {
        var clock = run.Clock;
        var path = document.Path;
        var file = document.File;
        var (plan, definitions) = document.Expand<IchimokuGridPlan>(IchimokuAdapter.Expand);
        var request = plan.Request();
        var output = run.Output(plan.Detail, plan.IncludeTrace, plan.IncludeSessions);
        var profiles = plan.LoadProfiles();
        var count = (int)(plan.Space?.Count ?? profiles.Length);
        IchimokuGridProfile Profile(int index)
        {
            if (plan.Space is not { } space) return profiles[index];
            var rank = space.Rank(index);
            var basis = profiles[0];
            var risk = space.Profile(rank);
            var budget = risk?.RiskBudgetUsd ?? space.Value("riskBudgetUsd", rank, basis.Config.RiskBudgetUsd);
            var limits = risk is null ? basis.Config.RiskLimits :
                new IchimokuRiskLimits(risk.DailyLossUsd, risk.WeeklyLossUsd, risk.DrawdownFraction);
            if (limits is not null)
                limits = limits with { DrawdownLimitEnabled = space.DrawdownEnabled(rank, limits.DrawdownLimitEnabled) };
            var ticks = (int)space.Value("exitSlippageTicks", rank, basis.Config.ExitSlippageTicks);
            return basis with
            {
                Id = FormattableString.Invariant($"profile-{rank + 1}"),
                Config = basis.Config with { RiskBudgetUsd = budget, ExitSlippageTicks = ticks, RiskLimits = limits },
                Options = basis.Options with { RiskBudgetUsd = budget, ExitSlippageTicks = ticks, RiskLimits = limits }
            };
        }
        var source = ExperimentSourceIdentity.Capture(Directory.GetCurrentDirectory(), plan.Protocol);
        var inputs = IchimokuManifest.Start(request, Json, plan.Protocol, source).Inputs;
        if (inputs.Single(i => i.Role == "protocol") != source.Protocol ||
            inputs.Single(i => i.Role == "config") != profiles[0].File)
            throw new InvalidDataException("Le protocole ou le profil initial a changé.");
        var common = inputs.Where(i => i.Role != "config").Append(file).Concat(definitions).ToArray();
        var code = Fingerprint(new
        {
            strategy = "Ichimoku", source.SourceSha256,
            assemblies = common.Where(i => i.Role.EndsWith("Assembly", StringComparison.Ordinal))
                .Select(i => new { i.Role, i.Sha256 })
        });
        var preflight = clock.Elapsed;
        var input = IchimokuInput.Prepare(request);
        // Aucun arrêt diagnostique demandé par cette commande. Contrôler le bloc entier avant publication.
        var minutes = input.Minutes.ToArray();
        if (minutes.Length == 0) throw new InvalidDataException("Aucune minute Ichimoku.");
        var start = minutes[0].Bar.OpenTimeUtc;
        var window = new MeasurementWindow(start, start, minutes[^1].Bar.CloseTimeUtc);
        var block = Fingerprint(new
        {
            version = "Ichimoku.ReplayMinutes.v1", plan.Command, plan.CoverageAssumption, window,
            inputs = common.Where(i => i.Role is not ("plan" or "protocol" or "definition") &&
                !i.Role.EndsWith("Assembly", StringComparison.Ordinal)).Select(i => new { i.Role, i.Sha256 })
        });
        var planId = Fingerprint(new
        {
            plan.Version, plan.Stage, code, source.Protocol.Sha256, block,
            profiles = profiles.Select(p => new { p.Id, p.Config })
        });
        if (plan.Space is { } space) planId = Fingerprint(new { planId, space.Identity });
        using var execution = run.Start(planId, count, "explore-ichimoku", output,
            common.Concat(profiles.Select(p => p.File)), Verify);
        var preparation = clock.Elapsed - preflight;
        var summary = await execution.Write(destination, Jobs());
        return new(planId, summary, run.Diagnostics(),
            preparation.TotalMilliseconds, execution.SimulationMs, clock.Elapsed.TotalMilliseconds, preflight.TotalMilliseconds);

        IEnumerable<Trial<IchimokuReplayOptions>> Trials(int first, int end, string preparationId)
        {
            for (var index = first; index < end; index++)
            {
                var profile = Profile(index);
                var ordinal = index + 1L;
                var evaluationId = Fingerprint(new { code, preparationId, window, profile.Config });
                var trialId = Fingerprint(new { planId, ordinal, evaluationId });
                yield return new(new(ordinal, preparationId, evaluationId, trialId), profile.Options, window, null);
            }
        }

        void Verify()
        {
            ExperimentFileManifest.Verify(common);
            foreach (var profile in profiles) ExperimentFileManifest.Verify([profile.File]);
            ExperimentSourceIdentity.Verify(source);
        }

        async IAsyncEnumerable<CampaignJob> Jobs()
        {
            var index = (int)(run.Selected ?? 1) - 1;
            var limit = (int)(run.Selected ?? count);
            while (index < limit)
            {
                var stress = Profile(index).Config.StressAmbiguity;
                var end = plan.Space is null ? index + 1 : limit;
                while (end < limit && profiles[end].Config.StressAmbiguity == stress) end++;
                var preparationId = Fingerprint(new { block, stress });
                var engine = new PreparedIchimokuBacktest(preparationId, () => minutes, window, input.Segments,
                    input.Exploratory, stress, input.Diagnostic, input.Diagnostic, input.Resolved);
                foreach (var batch in Batches(Trials(index, end, preparationId), planId, preparationId))
                {
                    await foreach (var job in execution.Run(engine, batch, output, (trial, result) =>
                    {
                        var profileIndex = checked((int)trial.Key.Ordinal - 1);
                        var profile = Profile(profileIndex);
                        var report = result.Trace is null ? null : input.Report(result.Trace);
                        var measures = Measures(input, trial, result);
                        if (plan.Space is { } axes && measures.Length == 1)
                        {
                            var scenario = JsonSerializer.SerializeToElement(axes.Scenario(axes.Rank(profileIndex)), Json);
                            measures[0] = measures[0] with { Scenario = scenario };
                        }
                        return run.Publish(new CampaignJob(profile.Id, plan.Stage, "explore-ichimoku",
                            measures, null, result.Status == TrialStatus.Failed ? result.Stop!.Reason : null)
                        {
                            Arguments = ["explore-ichimoku", path],
                            Protocol = plan.Protocol,
                            PlanManifest = new(planId, [.. common, profile.File], source),
                            EffectiveConfigSha256 = Fingerprint(profile.Config),
                            RiskBudgetUsd = profile.Config.RiskBudgetUsd,
                            DrawdownLimitEnabled = profile.Config.RiskLimits?.DrawdownLimitEnabled,
                            Trace = report is not null ? SerializeTrace(report) : null,
                            Parameters = JsonSerializer.SerializeToElement(new
                            {
                                config = profile.Config, plan.Command, plan.CoverageAssumption,
                                trial = new
                                {
                                    version = "qf.trial.v1", batch.BatchId, trial.Key, trial.Window, trial.Seed,
                                    economicId = EconomicId(plan.Stage, trial.Key.EvaluationId, trial.Seed),
                                    profileIndex, drawdownBasis = result.Metrics?.DrawdownBasis?.ToString(),
                                    result.Stop, result.Series
                                }
                            }, Json)
                        }, result);
                    }))
                        yield return job;
                }
                index = end;
            }
            execution.Complete();
        }
    }

    private static ReportMetrics[] Measures(
        IchimokuInput input,
        Trial<IchimokuReplayOptions> trial,
        TrialResult<IchimokuReplayReport> result)
    {
        if (result.Metrics is not { } metrics) return [];
        var policy = trial.Parameters.StressAmbiguity ? "ExploratoryAdverseExtreme" :
            input.Exploratory ? "ExploratoryAdverseFirst" : "Strict";
        var variant = policy + (input.Segments is null ? " / Unknown" : " / Provided");
        if (metrics.AmbiguousMinutes > 0) variant += $" / minutes ambiguës={metrics.AmbiguousMinutes}";
        var end = result.Stop?.LastProcessedUtc ?? trial.Window.EndExclusiveUtc;
        return [new ReportMetrics("Ichimoku", variant, null,
            JsonSerializer.SerializeToElement(trial.Window.StartUtc).GetString(),
            JsonSerializer.SerializeToElement(end).GetString(), metrics.Sessions, metrics.Trades, metrics.NetUsd,
            metrics.FeesUsd, metrics.MaxDrawdownUsd, null, metrics.DrawdownTriggered,
            result.Status == TrialStatus.Complete, result.Stop?.Reason)];
    }
}
