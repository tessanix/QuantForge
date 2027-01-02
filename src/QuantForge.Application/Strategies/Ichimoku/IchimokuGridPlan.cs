using QuantForge.Backtesting;
using QuantForge.Infrastructure;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

internal sealed record IchimokuProfile(string Id, string Settings);

internal sealed record IchimokuGridPlan(
    string Version,
    string Stage,
    string Protocol,
    string Command,
    string Data,
    IchimokuProfile[] Profiles,
    string? Sessions = null,
    string? Rolls = null,
    string? StatusDirectory = null,
    string? StatusManifest = null,
    string? CoverageAssumption = null,
    string? NormalizedDirectory = null,
    string? RawDirectory = null,
    bool IncludeSessions = false,
    bool? IncludeTrace = null,
    string? Detail = null
) {
    internal ParameterSpace? Space { get; init; }

    // Réutiliser exactement le même inventaire de pièces que la commande individuelle.
    public ExperimentRequest Request()
    {
        if (Version != "qf.ichimoku-grid.v1" || Stage is not ("Synthetic" or "Historical") ||
            string.IsNullOrWhiteSpace(Protocol) || string.IsNullOrWhiteSpace(Data) ||
            Profiles is not { Length: > 0 })
            throw new InvalidDataException("Plan Ichimoku absent ou invalide.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in Profiles)
            if (profile is null || string.IsNullOrWhiteSpace(profile.Settings) ||
                string.IsNullOrWhiteSpace(profile.Id) || !ids.Add(profile.Id) ||
                profile.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
                throw new InvalidDataException("Profil Ichimoku absent, incorrect ou répété.");

        var adapter = StrategyRegistry.Strategy("Ichimoku");
        var mode = adapter.Modes.SingleOrDefault(item => item.Command == Command)
            ?? throw new InvalidDataException("Commande Ichimoku inconnue.");
        var inputs = new Dictionary<string, string> { ["data"] = Data };
        void Add(string name, string? value)
        {
            if (value is not null) inputs.Add(name, value);
        }
        Add("sessions", Sessions);
        Add("rolls", Rolls);
        Add("statusDirectory", StatusDirectory);
        Add("statusManifest", StatusManifest);
        Add("coverageAssumption", CoverageAssumption);
        Add("normalizedDirectory", NormalizedDirectory);
        Add("rawDirectory", RawDirectory);
        return adapter.Bind(new("qf.definition.v1", adapter.Strategy, mode.Name, Stage, Protocol, Profiles[0].Settings, inputs));
    }

    public IchimokuGridProfile[] LoadProfiles()
    {
        var configurations = new HashSet<IchimokuReplayConfig>();
        return Profiles.Select(profile =>
        {
            var file = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["config"] = profile.Settings }).Single();
            var config = Load<IchimokuReplayConfig>(profile.Settings);
            if (config.RiskLimits is null && Space?.Axes.ContainsKey("riskProfile") != true &&
                Space?.Axes.ContainsKey("drawdownLimitEnabled") == true)
                throw new InvalidDataException("Le verrou exige un moniteur ou un profil de risque explicite.");
            if (!configurations.Add(config) || IncludeSessions && config.RiskLimits is null &&
                Space?.Axes.ContainsKey("riskProfile") != true)
                throw new InvalidDataException("Configuration répétée ou série demandée sans moniteur de risque.");
            if (config.StressAmbiguity && Command != "ichimoku-csv-observed")
                throw new InvalidDataException("Stress intraminute incompatible avec le profil strict.");
            return new IchimokuGridProfile(profile.Id, file, config, config.ToOptions());
        }).ToArray();
    }
}

internal sealed record IchimokuGridProfile(
    string Id,
    ExperimentFileFingerprint File,
    IchimokuReplayConfig Config,
    IchimokuReplayOptions Options);
