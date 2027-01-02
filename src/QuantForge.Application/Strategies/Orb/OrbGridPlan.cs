using static QuantForge.Application.ExplorationSupport;
using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;

namespace QuantForge.Application;

/// <summary>Plan déterministe sur séances fictives. Les deux axes sont ordonnés et sans doublon.</summary>
internal sealed record OrbGridPlan(
    string Version,
    string Protocol,
    string Strategy,
    string Options,
    string Data,
    int[] TriggerTicks,
    decimal[] MinimumRelativeVolume,
    bool IncludeSessions = false,
    bool? IncludeTrace = null,
    string? Detail = null
) {
    internal ParameterSpace? Space { get; init; }

    public void Validate()
    {
        if (Version != "qf.orb-grid.v1" || new[] { Protocol, Strategy, Options, Data }.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Version ou chemin du plan ORB invalide.");
        if (TriggerTicks is not { Length: > 0 } || MinimumRelativeVolume is not { Length: > 0 } ||
            TriggerTicks.Any(t => t <= 0) || MinimumRelativeVolume.Any(v => v <= 0) ||
            TriggerTicks.Distinct().Count() != TriggerTicks.Length ||
            MinimumRelativeVolume.Distinct().Count() != MinimumRelativeVolume.Length)
            throw new InvalidDataException("Les axes ORB exigent des valeurs positives, distinctes et non vides.");
    }
}

/// <summary>Les empreintes scientifiques portent sur les valeurs effectives, sans dépendre des chemins locaux.</summary>
internal sealed class OrbGrid
{
    private readonly OrbGridPlan _plan;
    private readonly OpeningRangeBreakoutSettings _strategy;
    private readonly BacktestOptions _options;
    private readonly string _executionId;
    private readonly string _economicContext;

    public PreparedEquityBacktest Engine { get; }
    public string PlanId { get; }
    public bool Extended => _plan.Space is { Axes.Count: > 2 };
    public object Scenario(long ordinal) => _plan.Space!.Scenario(_plan.Space.Rank(ordinal - 1));
    public long Count => _plan.Space?.Count ?? (long)_plan.TriggerTicks.Length * _plan.MinimumRelativeVolume.Length;

    public OrbGrid(
        OrbGridPlan plan,
        OpeningRangeBreakoutSettings strategy,
        BacktestOptions options,
        IReadOnlyList<ExperimentFileFingerprint> inputs,
        ExperimentSourceSnapshot source
    ) {
        _plan = plan;
        _strategy = strategy;
        _options = options;
        strategy.Validate();
        if (strategy.OpeningMinutes != DemoCsv.Schedule.RangeMinutes || options.FirstSessionOfWeekOnly)
            throw new InvalidDataException("Calendrier incompatible avec le profil ORB de démonstration.");
        var preparationId = Fingerprint(new
        {
            profile = "DemoCsv.v1",
            data = inputs.Single(i => i.Role == "data").Sha256,
            DemoCsv.Schedule,
            strategy.LookbackSessions
        });
        Engine = new(preparationId, DemoCsv.Parse(File.ReadLines(plan.Data)), DemoCsv.Schedule, strategy.LookbackSessions);
        var assemblies = inputs.Where(i => i.Role.EndsWith("Assembly", StringComparison.Ordinal))
            .OrderBy(i => i.Role, StringComparer.Ordinal).Select(i => new { i.Role, i.Sha256 }).ToArray();
        // Les options de base peuvent être remplacées par un axe. Seules les valeurs finales comptent.
        _economicContext = Fingerprint(new
        {
            preparationId, Engine.Window, source.SourceSha256, assemblies, strategy = "ORB"
        });
        _executionId = Fingerprint(new
        {
            preparationId,
            Engine.Window,
            source.SourceSha256,
            assemblies,
            strategy = "ORB",
            options
        });
        PlanId = Fingerprint(new
        {
            plan.Version,
            execution = _executionId,
            protocol = source.Protocol.Sha256,
            strategy,
            plan.TriggerTicks,
            plan.MinimumRelativeVolume
        });
        if (Extended) PlanId = Fingerprint(new { PlanId, plan.Space!.Identity });
        else if (plan.Space is { Excluded.Length: > 0 } space)
            PlanId = Fingerprint(new { PlanId, space.Excluded });
    }

    public string EconomicId(Trial<EquityParameters> trial) =>
        ExplorationSupport.EconomicId("Synthetic", new
        {
            context = _economicContext, trial.Parameters.Strategy, trial.Parameters.Execution
        }, trial.Seed);

    public (int TickIndex, int VolumeIndex) Coordinates(long ordinal)
    {
        var index = _plan.Space?.Rank(ordinal - 1) ?? ordinal - 1;
        if (_plan.Space is { } space)
            return (space.Coordinate("triggerTicks", index), space.Coordinate("minimumRelativeVolume", index));
        return ((int)(index / _plan.MinimumRelativeVolume.Length), (int)(index % _plan.MinimumRelativeVolume.Length));
    }

    private IEnumerable<Trial<EquityParameters>> Trials(long? selected)
    {
        for (long ordinal = selected ?? 1; ordinal <= (selected ?? Count); ordinal++)
        {
            var (tickIndex, volumeIndex) = Coordinates(ordinal);
            var settings = _strategy with
            {
                TriggerTicks = _plan.TriggerTicks[tickIndex],
                MinimumRelativeVolume = _plan.MinimumRelativeVolume[volumeIndex]
            };
            var options = _options;
            if (Extended)
            {
                var space = _plan.Space!;
                var rank = space.Rank(ordinal - 1);
                settings = settings with
                {
                    StopAtrFraction = space.Value("stopAtrFraction", rank, settings.StopAtrFraction),
                    MaxCandidates = (int)space.Value("maxCandidates", rank, settings.MaxCandidates),
                    RiskPerTradeEur = space.Value("riskPerTradeEur", rank, settings.RiskPerTradeEur),
                    MaxOpenRiskEur = space.Value("maxOpenRiskEur", rank, settings.MaxOpenRiskEur)
                };
                options = options with
                {
                    SlippageBps = space.Value("slippageBps", rank, options.SlippageBps),
                    StopFill = space.Choice("stopFill", rank, options.StopFill),
                    ExitMode = space.Choice("exitMode", rank, options.ExitMode),
                    DrawdownLimitEnabled = space.DrawdownEnabled(rank, options.DrawdownLimitEnabled)
                };
            }
            var evaluationId = Extended ? Fingerprint(new { execution = _executionId, settings, options })
                : Fingerprint(new { execution = _executionId, settings });
            var trialId = Fingerprint(new { PlanId, ordinal, evaluationId });
            yield return new(new(ordinal, Engine.PreparationId, evaluationId, trialId),
                new(settings, options, null), Engine.Window, null);
        }
    }

    public IEnumerable<TrialBatch<EquityParameters>> Batches(long? selected = null) =>
        ExplorationSupport.Batches(Trials(selected), PlanId, Engine.PreparationId);
}
