using QuantForge.Backtesting;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

internal sealed record IctProfile(string Id, string Settings);
internal sealed record IctEntryVariant(string Id, IctEntryParameters Parameters);

/// <summary>Les budgets et plafonds sont liés dans un profil de compte, jamais croisés séparément.</summary>
internal sealed record IctGridPlan(
    string Version,
    string Protocol,
    string Stage,
    IctBlock[] Blocks,
    IctProfile[] Profiles,
    IctEntryVariant[]? Entries = null,
    bool IncludeSessions = false,
    bool? IncludeTrace = null,
    string? Detail = null
) {
    internal ParameterSpace? Space { get; init; }

    public void Validate()
    {
        if (Version != "qf.ict-grid.v1" || Stage is not ("Synthetic" or "Historical") ||
            string.IsNullOrWhiteSpace(Protocol) || Blocks is not { Length: > 0 } ||
            Profiles is not { Length: > 0 } || Entries is { Length: 0 })
            throw new InvalidDataException("Plan ICT invalide ou vide.");

        static void ValidateIds(IEnumerable<string?> ids)
        {
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in ids)
                if (string.IsNullOrWhiteSpace(id) || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')) ||
                    !known.Add(id))
                    throw new InvalidDataException("Identifiant ICT absent, incorrect ou dupliqué.");
        }
        ValidateIds(Blocks.Select(b => b?.Id));
        ValidateIds(Profiles.Select(p => p?.Id));
        ValidateIds(Blocks.SelectMany(b => Profiles.Select(p => $"{b.Id}-{p.Id}")));
        if (Profiles.Any(p => string.IsNullOrWhiteSpace(p.Settings)))
            throw new InvalidDataException("Chemin de profil absent.");
        foreach (var block in Blocks)
        {
            IctReplay.SelectContract(block.Contract);
            if (new[] { block.Data, block.Sessions, block.PartitionManifest, block.StatusManifest,
                        block.StatusDirectory }.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Chemin du bloc ICT absent.");
        }
        if (Entries is not null)
        {
            ValidateIds(Entries.Select(e => e?.Id));
            if (Entries.Any(e => e.Parameters is null) ||
                Entries.Select(e => e.Parameters).Distinct().Count() != Entries.Length)
                throw new InvalidDataException("Paramètres d'entrée absents ou dupliqués.");
        }
    }
}

internal sealed record IctGridBlock(
    string PreparationId,
    IctValidatedInput Input,
    IReadOnlyList<ExperimentFileFingerprint> Inputs);

internal sealed record IctGridProfile(
    string Id,
    IctReplaySettings Settings,
    ExperimentFileFingerprint File);

internal sealed class IctGrid
{
    private readonly string _codeId;
    private readonly bool _explicitEntries;
    public string PlanId { get; }
    public IctGridProfile[] Profiles { get; }
    private readonly ParameterSpace? _space;
    private readonly IctEntryVariant[] _entries;
    public int EntryCount => (int)(_space?.Count ?? _entries.Length);

    public IctEntryVariant Entry(int index)
    {
        if (_space is null) return _entries[index];
        var rank = _space.Rank(index);
        var defaults = new IctEntryParameters();
        return new(FormattableString.Invariant($"entry-{rank + 1}"), defaults with
        {
            MinimumAtrPoints = _space.Value("minimumAtrPoints", rank, defaults.MinimumAtrPoints),
            WickDistanceAtr = _space.Value("wickDistanceAtr", rank, defaults.WickDistanceAtr),
            OppositeWickAtr = _space.Value("oppositeWickAtr", rank, defaults.OppositeWickAtr)
        });
    }
    private IctReplaySettings Execution(int profile, int entry)
    {
        var settings = Profiles[profile].Settings;
        if (_space is null) return settings;
        var rank = _space.Rank(entry);
        var risk = _space.Profile(rank);
        var limits = settings.RiskLimits;
        return settings with
        {
            ExitSlippageTicks = (int)_space.Value("exitSlippageTicks", rank, settings.ExitSlippageTicks),
            RiskBudgetUsd = risk?.RiskBudgetUsd ?? settings.RiskBudgetUsd,
            RiskLimits = new IctRiskLimits(risk?.DailyLossUsd ?? limits.DailyLossUsd,
                risk?.WeeklyLossUsd ?? limits.WeeklyLossUsd, risk?.DrawdownFraction ?? limits.DrawdownFraction,
                _space.DrawdownEnabled(rank, limits.DrawdownLimitEnabled))
        };
    }

    public IctGridBlock[] Blocks { get; }
    public long Count => checked((long)Blocks.Length * Profiles.Length * EntryCount);

    public IctGrid(
        IctGridPlan plan,
        ExperimentSourceSnapshot source,
        IReadOnlyList<ExperimentFileFingerprint> common
    ) {
        _space = plan.Space;
        _explicitEntries = plan.Entries is not null || _space is not null;
        _entries = plan.Entries ?? [new("default", new())];
        Profiles = plan.Profiles.Select(p =>
        {
            var file = ExperimentFileManifest.Capture(new Dictionary<string, string> { ["config"] = p.Settings }).Single();
            return new IctGridProfile(p.Id, Load<IctReplaySettings>(p.Settings), file);
        }).ToArray();
        if (Profiles.Select(p => p.Settings).Distinct().Count() != Profiles.Length ||
            Profiles.Any(p => p.Settings.AllowMissingMinutes != Profiles[0].Settings.AllowMissingMinutes))
            throw new InvalidDataException("Profils de compte identiques ou modes de lacunes incompatibles.");

        // Ces validations sont indépendantes. Les faire avant la lecture des partitions.
        foreach (var profile in Profiles) new IctParameters(Entry(0).Parameters, profile.Settings).Validate();
        foreach (var entry in _entries) new IctParameters(entry.Parameters, Profiles[0].Settings).Validate();
        Blocks = plan.Blocks.Select(ValidateBlock).ToArray();
        if (Blocks.Select(b => b.PreparationId).Distinct().Count() != Blocks.Length)
            throw new InvalidDataException("Bloc de données ICT répété.");

        _codeId = Fingerprint(new
        {
            strategy = "ICT", source.SourceSha256,
            assemblies = common.Where(i => i.Role.EndsWith("Assembly", StringComparison.Ordinal))
                .OrderBy(i => i.Role, StringComparer.Ordinal).Select(i => new { i.Role, i.Sha256 })
        });
        PlanId = Fingerprint(new
        {
            plan.Version, plan.Stage, code = _codeId, protocol = source.Protocol.Sha256,
            blocks = Blocks.Select(b => new { b.Input.Block.Id, b.PreparationId }),
            profiles = Profiles.Select(p => new { p.Id, p.Settings }),
            entries = plan.Entries
        });
        if (_space is not null) PlanId = Fingerprint(new { PlanId, _space.Identity });
    }

    private IctGridBlock ValidateBlock(IctBlock block)
    {
        var files = ExperimentFileManifest.Capture(new Dictionary<string, string>
        {
            ["data"] = block.Data, ["sessions"] = block.Sessions, ["partitionManifest"] = block.PartitionManifest,
            ["statusManifest"] = block.StatusManifest, ["statusData"] = block.StatusData
        });
        var id = Fingerprint(new
        {
            profile = "ICT.Hypothetical.BarCloseAssumed.v1",
            block.Contract,
            Profiles[0].Settings.AllowMissingMinutes,
            inputs = files.Select(i => new { i.Role, i.Sha256 })
        });
        return new(id, IctReplay.ValidateBlock(block, Json), files);
    }

    public string JobId(IctBlock block, IctGridProfile profile, IctEntryVariant entry) =>
        $"{block.Id}-{profile.Id}" + (_explicitEntries ? $"@{entry.Id}" : "");

    public (int Profile, int Entry) Coordinates(long ordinal) =>
        ((int)((ordinal - 1) / EntryCount % Profiles.Length), (int)((ordinal - 1) % EntryCount));

    public IEnumerable<Trial<IctParameters>> Trials(PreparedIctBacktest engine, long offset, long? selected = null)
    {
        var end = selected ?? offset + (long)Profiles.Length * EntryCount;
        for (long ordinal = selected ?? offset + 1; ordinal <= end; ordinal++)
        {
            var (profile, entry) = Coordinates(ordinal);
            var parameters = new IctParameters(Entry(entry).Parameters, Execution(profile, entry));
            var evaluationId = Fingerprint(new { code = _codeId, engine.PreparationId, engine.Window, parameters });
            var trialId = Fingerprint(new { PlanId, ordinal, evaluationId });
            yield return new(new(ordinal, engine.PreparationId, evaluationId, trialId), parameters, engine.Window, null);
        }
    }
}
