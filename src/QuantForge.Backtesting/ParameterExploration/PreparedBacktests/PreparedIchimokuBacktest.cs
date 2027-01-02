namespace QuantForge.Backtesting.Exploration;

/// <summary>
/// Profil de rejeu figé. L'appelant contrôle les preuves, le calendrier et fournit à chaque essai
/// une énumération indépendante des mêmes minutes. Aucun indicateur ou curseur de roulement partagé.
/// </summary>
public sealed class PreparedIchimokuBacktest : IPreparedBacktest<IchimokuReplayOptions, IchimokuReplayReport>
{
    private readonly Func<IEnumerable<IchimokuReplayMinute>> _minutes;
    private readonly FuturesContractSegment[]? _segments;
    private readonly bool _exploratory;
    private readonly bool _stressAmbiguity;
    private readonly bool _allowMissingBarMinutes;
    private readonly bool _requireFlatAtBreak;
    private readonly bool _allowResolvedInterruptions;
    private readonly DateTimeOffset? _traceAtUtc;

    public string PreparationId { get; }
    public MeasurementWindow Window { get; }

    public PreparedIchimokuBacktest(
        string preparationId,
        Func<IEnumerable<IchimokuReplayMinute>> minutes,
        MeasurementWindow window,
        IReadOnlyList<FuturesContractSegment>? segments = null,
        bool exploratory = false,
        bool stressAmbiguity = false,
        bool allowMissingBarMinutes = false,
        bool requireFlatAtBreak = false,
        bool allowResolvedInterruptions = false,
        DateTimeOffset? traceAtUtc = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparationId);
        ArgumentNullException.ThrowIfNull(minutes);
        ArgumentNullException.ThrowIfNull(window);
        if (!IsUtc(window) || window.WarmupStartUtc != window.StartUtc ||
            window.EndExclusiveUtc <= window.StartUtc ||
            window.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            window.EndExclusiveUtc.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("Fenêtre Ichimoku UTC invalide ou amorçage séparé.", nameof(window));
        // L'instant de réception recherché peut suivre la clôture de la dernière bougie admissible.
        if (traceAtUtc is { } at && (at.Offset != TimeSpan.Zero || at <= window.StartUtc))
            throw new ArgumentException("Instant de trace UTC invalide.", nameof(traceAtUtc));
        if (stressAmbiguity && !exploratory)
            throw new ArgumentException("Le stress intraminute exige le mode exploratoire.", nameof(stressAmbiguity));

        PreparationId = preparationId;
        Window = window;
        _minutes = minutes;
        _segments = segments?.ToArray();
        if (_segments is not null) _ = new FuturesRollSchedule(_segments);
        _exploratory = exploratory;
        _stressAmbiguity = stressAmbiguity;
        _allowMissingBarMinutes = allowMissingBarMinutes;
        _requireFlatAtBreak = requireFlatAtBreak;
        _allowResolvedInterruptions = allowResolvedInterruptions;
        _traceAtUtc = traceAtUtc;
    }

    private static bool IsUtc(MeasurementWindow window) =>
        window.WarmupStartUtc.Offset == TimeSpan.Zero && window.StartUtc.Offset == TimeSpan.Zero &&
        window.EndExclusiveUtc.Offset == TimeSpan.Zero;

    public TrialResult<IchimokuReplayReport> Run(
        Trial<IchimokuReplayOptions> trial,
        OutputRequest output,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(trial);
        ArgumentNullException.ThrowIfNull(output);
        if (trial.Key?.PreparationId != PreparationId || trial.Window != Window || !IsUtc(trial.Window) ||
            trial.Seed.HasValue || trial.Parameters?.StressAmbiguity != _stressAmbiguity)
            throw new ArgumentException("Bloc, fenêtre ou politique intraminute incompatible.", nameof(trial));
        if (output.IncludeSessions && trial.Parameters.RiskLimits is null)
            throw new ArgumentException("La série Ichimoku exige le suivi du risque.", nameof(output));

        DateTimeOffset? attempted = null, lastProcessed = null;
        IEnumerable<IchimokuReplayMinute> Read()
        {
            foreach (var minute in _minutes())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (minute?.Bar is not { } bar || bar.CloseTimeUtc > Window.EndExclusiveUtc ||
                    (lastProcessed is null && bar.OpenTimeUtc != Window.StartUtc))
                    throw new InvalidDataException("Minute Ichimoku absente ou hors fenêtre.");
                attempted = bar.AvailableAtUtc;
                yield return minute;
                lastProcessed = bar.CloseTimeUtc;
                attempted = null;
            }
        }

        IchimokuOutcome replay;
        try
        {
            var rolls = _segments is null ? null : new FuturesRollSchedule(_segments);
            replay = IchimokuReplay.RunCore(Read(), trial.Parameters, output, rolls, _exploratory, _allowMissingBarMinutes,
                _requireFlatAtBreak, _allowResolvedInterruptions, _traceAtUtc, _traceAtUtc.HasValue ? _ => { } : null);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or OverflowException)
        {
            // Le moteur natif ne fournit aucun instantané du compte après exception.
            return new(trial.Key, TrialStatus.Failed, null,
                new("Replay", error.Message, attempted, false, lastProcessed, null), null, null);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (replay.EndUtc is null)
            return new(trial.Key, TrialStatus.Failed, null,
                new("Replay", "Période Ichimoku absente.", null, false, null, null), null, null);

        var stop = StopReason(replay);
        var complete = stop is null;
        if (trial.Parameters.InitialUsd + replay.NetUsd != replay.BalanceUsd ||
            complete && (replay.EquityUsd != replay.BalanceUsd ||
                replay.LastRiskEquityUsd is { } last && last != replay.EquityUsd))
            throw new InvalidDataException("Solde ou valeur finale Ichimoku non rapprochés.");

        // Le rapport natif inclut la séance en cours à l'arrêt. Écarter cette borne incertaine de la série.
        var monitored = trial.Parameters.RiskLimits is not null;
        if (!complete && replay.Series is { Count: > 0 } series) series.RemoveAt(series.Count - 1);
        var metrics = new TrialMetrics(monitored ? replay.Sessions : null, replay.Trades, complete ? replay.NetUsd : null,
            null, null, null, monitored ? replay.DrawdownTriggered : null, null, null)
        {
            AmbiguousMinutes = replay.AmbiguousMinutes
        };
        return new(trial.Key, complete ? TrialStatus.Complete : TrialStatus.Incomplete,
            metrics, stop, replay.Series, replay.Report) { Transactions = replay.Transactions };
    }

    private TrialStop? StopReason(IchimokuOutcome replay)
    {
        var reserved = replay.FinalReservation is not null;
        var reason = replay.TraceStoppedAtUtc.HasValue ? "Trace diagnostique interrompue." :
            reserved || replay.HasOpenPosition ? "Engagement Ichimoku actif." :
            replay.EndUtc != Window.EndExclusiveUtc ? "Fin de fenêtre Ichimoku non atteinte." : null;
        if (reason is null) return null;
        var remaining = new Exposure(reserved && !replay.HasOpenPosition ? 1 : 0, replay.HasOpenPosition ? 1 : 0,
            reserved ? 1 : 0, null, replay.FinalReservation?.RiskUsd ?? 0m);
        return new(replay.TraceStoppedAtUtc.HasValue ? "Trace" : "Finish", reason,
            replay.TraceStoppedAtUtc ?? replay.EndUtc, false, replay.EndUtc, remaining);
    }
}
