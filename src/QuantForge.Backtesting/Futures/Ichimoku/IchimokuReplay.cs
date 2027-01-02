using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;
using QuantForge.Core;
using System.Text.Json.Serialization;

namespace QuantForge.Backtesting;

public sealed record IchimokuReplayMinute(
    Candle Bar,
    Candle? PriorSession,
    DateTimeOffset LiquidationBarStartUtc,
    bool ScheduledBreak = false,
    bool? HighBeforeLow = null,
    bool MissingBarBefore = false,
    IReadOnlyList<DateTimeOffset>? MissingBarMinutesBefore = null,
    bool ResolvedInterruption = false
);

/// <summary>Budgets et coûts synthétiques en USD. Le risque est plafonné par opération.</summary>
public sealed record IchimokuReplayOptions(
    decimal InitialUsd,
    decimal RiskBudgetUsd,
    decimal EsMarginUsd,
    decimal MesMarginUsd,
    decimal EsRoundTripFeeUsd,
    decimal MesRoundTripFeeUsd,
    int ExitSlippageTicks,
    TimeZoneInfo StrategyZone,
    bool StressAmbiguity = false,
    IchimokuRiskLimits? RiskLimits = null
);

/// <summary>Seuils de perte en USD et drawdown relatif au sommet de valeur du compte.</summary>
public sealed record IchimokuRiskLimits(decimal DailyLossUsd, decimal WeeklyLossUsd, decimal DrawdownFraction)
{
    public bool DrawdownLimitEnabled { get; init; } = true;
}

public sealed record IchimokuRiskEvent(
    DateTimeOffset AtUtc,
    DateOnly SessionDate,
    string? Reason,
    decimal EquityUsd,
    decimal PeakUsd,
    bool PendingOrderCancelled
);

public sealed record IchimokuRiskSession(
    DateOnly SessionDate,
    DateTimeOffset LastAvailableAtUtc,
    decimal LastClose,
    decimal EquityUsd,
    decimal PeakUsd,
    string? Reason
);

public sealed record IchimokuReplayDecision(DateTimeOffset AtUtc, IchimokuSignal Signal, FuturesSizingResult Size);
public sealed record IchimokuReplayAmbiguity(DateTimeOffset BarStartUtc, DateTimeOffset AvailableAtUtc, string Reason);
/// <summary>Minute admise à plat par l'appelant ; les preuves de statut sont fournies séparément.</summary>
public sealed record IchimokuResolvedInterruption(DateTimeOffset BarStartUtc, DateTimeOffset AvailableAtUtc, string? ContractId);

/// <summary>État simulé après une bougie disponible ; les prix sont des niveaux théoriques en points.</summary>
public sealed record IchimokuProtectionTrace(
    DateTimeOffset AtUtc,
    DateTimeOffset BarStartUtc,
    bool HasPendingOrder,
    bool HasOpenPosition,
    string? Contract,
    string? ExpiryId,
    int Quantity,
    decimal? EntryPrice,
    decimal? Stop,
    decimal? Target
);
public sealed record IchimokuMissingBar(
    DateTimeOffset StartUtc,
    DateTimeOffset DetectedAtUtc,
    string? ContractId,
    string Assumption,
    string EngagementState
) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatusSource { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatusSha256 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastStatusReceivedUtc { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatusInstrumentId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastStatusEventUtc { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastStatusAction { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastStatusTrading { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StatusCoverageAssumption { get; init; }
}
public sealed record IchimokuReplayTrade(
    string Contract,
    string? ExpiryId,
    int Quantity,
    DateTimeOffset EntryAtUtc,
    decimal EntryPrice,
    DateTimeOffset ExitAtUtc,
    decimal ExitPrice,
    decimal NetUsd
);

public sealed record IchimokuReplayReport(
    string ExpiryStatus,
    string IntrabarPolicy,
    int AmbiguousMinutes,
    IReadOnlyList<IchimokuReplayAmbiguity> Ambiguities,
    DateTimeOffset? StartUtc,
    DateTimeOffset? EndUtc,
    decimal BalanceUsd,
    decimal EquityUsd,
    IReadOnlyList<IchimokuFuturesBrokerEvent> Events,
    IReadOnlyList<IchimokuReplayDecision> Decisions,
    IReadOnlyList<IchimokuReplayTrade> Trades,
    IReadOnlyList<IchimokuRiskEvent> RiskEvents,
    IReadOnlyList<IchimokuRiskSession> RiskSessions,
    FuturesSizingResult? FinalReservation,
    bool HasOpenPosition
) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MissingBarPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MissingBarResets { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IchimokuMissingBar>? MissingBars { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IntraminuteStatusPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ScheduledBreakPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResolvedInterruptionPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<IchimokuResolvedInterruption>? ResolvedInterruptions { get; init; }
    /// <summary>Indique que le rapport s'arrête à une trace diagnostique et décrit uniquement un préfixe.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? TraceStoppedAtUtc { get; init; }
}

/// <summary>État terminal et mesures cumulées, sans journal natif en mode compact.</summary>
internal sealed record IchimokuOutcome(
    DateTimeOffset? EndUtc,
    DateTimeOffset? TraceStoppedAtUtc,
    decimal BalanceUsd,
    decimal EquityUsd,
    FuturesSizingResult? FinalReservation,
    bool HasOpenPosition,
    int Trades,
    decimal NetUsd,
    int AmbiguousMinutes,
    int Sessions,
    bool DrawdownTriggered,
    decimal? LastRiskEquityUsd,
    List<SessionMeasure>? Series,
    IReadOnlyList<TradeMeasure>? Transactions,
    IchimokuReplayReport? Report);

public static class IchimokuReplay
{
    /// <summary>
    /// Une trace optionnelle s'exécute une seule fois après la bougie disponible à l'instant UTC demandé,
    /// puis arrête l'énumération : le rapport décrit exclusivement ce préfixe, pas une performance complète.
    /// L'appelant doit fournir un flux de minutes ordonnées et des données disponibles causalement.
    /// </summary>
    public static IchimokuReplayReport Run(
        IEnumerable<IchimokuReplayMinute> source,
        IchimokuReplayOptions options,
        FuturesRollSchedule? rollSchedule = null,
        bool exploratory = false,
        bool allowMissingBarMinutes = false,
        bool requireFlatAtBreak = false,
        bool allowResolvedInterruptions = false,
        DateTimeOffset? traceAtUtc = null,
        Action<IchimokuProtectionTrace>? trace = null
    ) => RunCore(source, options, new(false, true), rollSchedule, exploratory, allowMissingBarMinutes,
        requireFlatAtBreak, allowResolvedInterruptions, traceAtUtc, trace).Report!;

    internal static IchimokuOutcome RunCore(
        IEnumerable<IchimokuReplayMinute> source,
        IchimokuReplayOptions options,
        OutputRequest output,
        FuturesRollSchedule? rollSchedule,
        bool exploratory,
        bool allowMissingBarMinutes,
        bool requireFlatAtBreak,
        bool allowResolvedInterruptions,
        DateTimeOffset? traceAtUtc,
        Action<IchimokuProtectionTrace>? trace
    ) {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.StrategyZone);
        if (traceAtUtc.HasValue != (trace is not null) || (traceAtUtc.HasValue && traceAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("La trace exige un instant UTC et un callback ensemble.");
        if (options.RiskBudgetUsd < 0 || options.EsMarginUsd <= 0 || options.MesMarginUsd <= 0 ||
            options.EsRoundTripFeeUsd < 0 || options.MesRoundTripFeeUsd < 0 || options.ExitSlippageTicks < 0)
            throw new ArgumentException("Options futures invalides.");
        if (options.StressAmbiguity && !exploratory)
            throw new ArgumentException("Le stress intraminute exige le mode exploratoire.");
        var broker = new IchimokuFuturesBroker(options.InitialUsd, options.ExitSlippageTicks, exploratory, options.StressAmbiguity);
        var limits = options.RiskLimits;
        var monitor = limits is null ? null : new LossLimitMonitor(options.InitialUsd, 1m,
            limits.DailyLossUsd, limits.WeeklyLossUsd, limits.DrawdownFraction, limits.DrawdownLimitEnabled);
        var indicators = new IchimokuIndicators(options.StrategyZone);
        List<IchimokuFuturesBrokerEvent>? events = output.IncludeTrace ? [] : null;
        List<IchimokuReplayAmbiguity>? ambiguities = output.IncludeTrace ? [] : null;
        List<IchimokuReplayDecision>? decisions = output.IncludeTrace ? [] : null;
        List<IchimokuReplayTrade>? trades = output.IncludeTrace ? [] : null;
        List<IchimokuRiskEvent>? riskEvents = output.IncludeTrace ? [] : null;
        List<IchimokuRiskSession>? riskSessions = output.IncludeTrace ? [] : null;
        List<TradeMeasure>? transactions = output.IncludeTrades ? [] : null;
        List<SessionMeasure>? series = output.IncludeSessions ? [] : null;
        var tradeCount = 0;
        var priorTradeCount = 0;
        var netUsd = 0m;
        var sessionCount = 0;
        var drawdownTriggered = false;
        var openingUsd = options.InitialUsd;
        Candle? previous = null;
        decimal? entryPrice = null;
        DateTimeOffset entryAt = default;
        DateTimeOffset activeLiquidation = default;
        string? activeExpiry = null;
        DateTimeOffset? contractStart = null;
        DateTimeOffset? startUtc = null;
        DateOnly? riskSession = null;
        string? riskReason = null;
        decimal lastRiskEquity = options.InitialUsd;
        decimal lastRiskPeak = options.InitialUsd;
        var missingBarResets = 0;
        List<IchimokuMissingBar>? missingBars = output.IncludeTrace && allowMissingBarMinutes ? [] : null;
        List<IchimokuResolvedInterruption>? resolvedInterruptions = output.IncludeTrace && allowResolvedInterruptions ? [] : null;
        var traced = false;

        void EndSession(DateOnly date, Candle last)
        {
            riskSessions?.Add(new(date, last.AvailableAtUtc, last.Close, lastRiskEquity, lastRiskPeak, riskReason));
            series?.Add(new(date, openingUsd, lastRiskEquity, tradeCount - priorTradeCount));
            priorTradeCount = tradeCount;
            openingUsd = lastRiskEquity;
            sessionCount++;
        }

        foreach (var inputMinute in source)
        {
            var minute = inputMinute;
            var bar = minute.Bar;
            startUtc ??= bar.OpenTimeUtc;
            var now = bar.AvailableAtUtc;
            if (traceAtUtc.HasValue && now > traceAtUtc.Value)
                throw new InvalidOperationException("Instant de trace non rencontré avant la bougie suivante.");
            if (minute.ResolvedInterruption)
            {
                // L'appelant vérifie les transitions et les sources : ce marqueur ne prouve aucun remplissage.
                if (!allowResolvedInterruptions || rollSchedule is null || previous is null || minute.ScheduledBreak || minute.MissingBarBefore ||
                    minute.MissingBarMinutesBefore is { Count: > 0 } || previous.CloseTimeUtc != bar.OpenTimeUtc ||
                    previous.AvailableAtUtc > bar.OpenTimeUtc ||
                    bar.OpenTimeUtc.Offset != TimeSpan.Zero || bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) || bar.AvailableAtUtc != bar.CloseTimeUtc ||
                    minute.LiquidationBarStartUtc <= bar.CloseTimeUtc)
                    throw new InvalidOperationException($"Interruption résolue non autorisée ou frontière incompatible : {bar.OpenTimeUtc:O}.");
                if (broker.Account.Reservation is not null)
                    throw new InvalidOperationException($"Engagement actif pendant l'interruption : {bar.OpenTimeUtc:O}, contrat {rollSchedule?.ContractId ?? "inconnu"}.");
            }
            if (requireFlatAtBreak && minute.ScheduledBreak && broker.Account.Reservation is not null)
                throw new InvalidOperationException($"Engagement actif pendant une pause avant {bar.OpenTimeUtc:O}, contrat {rollSchedule?.ContractId ?? "inconnu"}.");
            if (minute.MissingBarBefore)
            {
                if (!allowMissingBarMinutes || previous is null || bar.OpenTimeUtc <= previous.CloseTimeUtc)
                    throw new InvalidOperationException("Minute ouverte sans bougie non autorisée ou intervalle invalide.");
                if (minute.MissingBarMinutesBefore is not { Count: > 0 } missingMinutes)
                    throw new InvalidOperationException("Instants des minutes sans bougie manquants.");
                if (minute.ScheduledBreak)
                    throw new InvalidOperationException("Lacune et pause simultanées non prises en charge.");
                var expectedMissing = previous.CloseTimeUtc;
                foreach (var missing in missingMinutes)
                {
                    if (missing.Offset != TimeSpan.Zero || missing.Ticks % TimeSpan.TicksPerMinute != 0 ||
                        missing != expectedMissing || missing.AddMinutes(1) > bar.OpenTimeUtc)
                        throw new InvalidOperationException("Instant de minute sans bougie invalide ou hors ordre.");
                    expectedMissing = missing.AddMinutes(1);
                }
                if (expectedMissing != bar.OpenTimeUtc)
                    throw new InvalidOperationException("Intervalle sans bougie partiellement déclaré.");
                if (broker.Account.Reservation is not null)
                    throw new InvalidOperationException($"Engagement actif pendant la minute sans bougie {missingMinutes[0]:O}, contrat {rollSchedule?.ContractId ?? "inconnu"}.");
                foreach (var missing in missingMinutes)
                    missingBars?.Add(new(missing, now, rollSchedule?.ContractId, "AssumedCompleteSourceNoTrades", "Flat"));
                // Variante diagnostique : aucune donnée de prix n'est inventée et tout historique d'indicateur est réinitialisé.
                indicators = new IchimokuIndicators(options.StrategyZone);
                missingBarResets++;
            }
            else if (minute.MissingBarMinutesBefore is { Count: > 0 })
                throw new InvalidOperationException("Instants sans bougie non signalés.");
            if (rollSchedule is not null)
            {
                var changed = rollSchedule.Advance(bar.OpenTimeUtc, broker.Account.Reservation is not null);
                if (changed && minute.MissingBarBefore)
                    throw new InvalidOperationException("Lacune et changement d'échéance simultanés non pris en charge.");
                if (changed && minute.ResolvedInterruption)
                    throw new InvalidOperationException("Interruption et changement d'échéance simultanés non pris en charge.");
                if (contractStart is null || changed) contractStart = bar.OpenTimeUtc;
                if (changed) indicators = new IchimokuIndicators(options.StrategyZone);
                if (minute.PriorSession is not null && minute.PriorSession.OpenTimeUtc < contractStart)
                    minute = minute with { PriorSession = null };
            }
            if (entryPrice.HasValue && minute.PriorSession is null)
                throw new ArgumentException("Référence de séance requise pendant une position.");
            if (broker.Account.Reservation is not null && minute.LiquidationBarStartUtc != activeLiquidation &&
                (!exploratory || bar.OpenTimeUtc <= activeLiquidation))
                throw new ArgumentException("La liquidation ne peut changer pendant un engagement.");
            if (minute.ResolvedInterruption)
                resolvedInterruptions?.Add(new(bar.OpenTimeUtc, now, rollSchedule?.ContractId));
            var snapshot = indicators.Observe(bar, minute.PriorSession, now, minute.ScheduledBreak);
            // Convention exploratoire : la date de liquidation UTC identifie la séance.
            // Un calendrier de marché vérifié devra fournir explicitement la date de séance.
            var sessionDate = DateOnly.FromDateTime(minute.LiquidationBarStartUtc.UtcDateTime);
            if (monitor is not null && riskSession != sessionDate)
            {
                if (riskSession.HasValue && previous is not null)
                    EndSession(riskSession.Value, previous);
                var openingEquity = broker.ProjectedEquityUsd(previous?.Close ?? bar.Open);
                monitor.BeginDay(sessionDate, openingEquity);
                riskSession = sessionDate;
                var openingReason = monitor.Observe(openingEquity);
                if (openingReason != riskReason)
                {
                    drawdownTriggered |= openingReason == "DrawdownLimit";
                    riskEvents?.Add(new(now, sessionDate, openingReason, openingEquity, monitor.PeakUsd,
                        openingReason is not null && broker.HasPendingOrder));
                    riskReason = openingReason;
                }
                broker.SetEntryBlocked(openingReason is not null);
            }
            var reserved = broker.Account.Reservation;
            var isLong = broker.Account.IsLong;
            var item = broker.Observe(bar, now, previous?.Close ?? bar.Open,
                snapshot?.Tenkan ?? bar.Close, minute.HighBeforeLow);
            if (broker.AmbiguityReason is { } ambiguity)
                ambiguities?.Add(new(bar.OpenTimeUtc, now, ambiguity));
            if (item is not null)
            {
                events?.Add(item);
                if (item.Execution.Kind == "Filled")
                {
                    entryPrice = item.FillPrice!.Value;
                    entryAt = now;
                }
                else if (item.Execution.Kind == "Closed")
                {
                    if (item.SameBarEntryPrice is { } sameBarEntry)
                    {
                        entryPrice = sameBarEntry;
                        entryAt = now;
                    }
                    // La sortie inclut déjà le glissement. Les frais aller-retour sont déjà déduits du net.
                    tradeCount++;
                    netUsd += item.NetUsd!.Value;
                    transactions?.Add(new(reserved!.Contract!, reserved.Quantity, entryPrice!.Value,
                        item.FillPrice!.Value, item.NetUsd!.Value, reserved.RoundTripFeesUsd, sessionDate,
                        entryAt, now, item.Execution.Reason, activeExpiry, isLong));
                    trades?.Add(new(reserved!.Contract!, activeExpiry, reserved.Quantity, entryAt, entryPrice!.Value,
                        now, item.FillPrice!.Value, item.NetUsd!.Value));
                    entryPrice = null;
                }
            }
            if (monitor is not null)
            {
                var equityNow = broker.ProjectedEquityUsd(bar.Close);
                var observedReason = monitor.Observe(equityNow);
                if (observedReason != riskReason)
                {
                    drawdownTriggered |= observedReason == "DrawdownLimit";
                    riskEvents?.Add(new(now, sessionDate, observedReason, equityNow, monitor.PeakUsd,
                        observedReason is not null && broker.HasPendingOrder));
                    riskReason = observedReason;
                }
                broker.SetEntryBlocked(observedReason is not null);
                lastRiskEquity = equityNow;
                lastRiskPeak = monitor.PeakUsd;
            }
            if (snapshot is not null && broker.Account.Reservation is null && now < minute.LiquidationBarStartUtc)
            {
                var signal = IchimokuEntry.Evaluate(snapshot, now);
                if (signal is not null)
                {
                    var input = new FuturesRiskInput(signal.Entry, signal.Stop, signal.IsLong,
                        Math.Max(0, broker.Account.AvailableUsd), options.RiskBudgetUsd, options.ExitSlippageTicks,
                        options.EsMarginUsd, options.MesMarginUsd, options.EsRoundTripFeeUsd, options.MesRoundTripFeeUsd);
                    var expiry = now.AddMinutes(10);
                    if (expiry > minute.LiquidationBarStartUtc) expiry = minute.LiquidationBarStartUtc;
                    var size = broker.Submit(signal, input, now, expiry, minute.LiquidationBarStartUtc);
                    decisions?.Add(new(now, signal, size));
                    if (size.Quantity > 0)
                    {
                        activeLiquidation = minute.LiquidationBarStartUtc;
                        activeExpiry = rollSchedule?.ContractId;
                    }
                }
            }
            previous = bar;
            if (traceAtUtc.HasValue && now == traceAtUtc.Value)
            {
                var reservation = broker.Account.Reservation;
                var pending = broker.HasPendingOrder;
                var position = broker.HasOpenPosition;
                var levels = broker.DiagnosticLevels;
                if ((pending && position) || ((pending || position) != (reservation is not null)) ||
                    ((pending || position) && (!levels.Stop.HasValue || !levels.Target.HasValue)) ||
                    (position && !entryPrice.HasValue) || (pending && !levels.PendingEntry.HasValue))
                    throw new InvalidOperationException("État de protection incohérent pour la trace.");
                trace!(new(now, bar.OpenTimeUtc, pending, position, reservation?.Contract,
                    reservation is null ? null : activeExpiry, reservation?.Quantity ?? 0,
                    position ? entryPrice : levels.PendingEntry, levels.Stop, levels.Target));
                traced = true;
                // Un arrêt au point observé interdit de demander la bougie suivante à l'énumérateur.
                break;
            }
        }
        if (traceAtUtc.HasValue && !traced)
            throw new InvalidOperationException("Instant de trace absent du flux disponible.");
        if (monitor is not null && riskSession.HasValue && previous is not null)
            EndSession(riskSession.Value, previous);
        // Valeur terminale de liquidation projetée, frais et glissement de sortie inclus.
        var equity = entryPrice.HasValue ? broker.ProjectedEquityUsd(previous!.Close) : broker.Account.BalanceUsd;
        var report = output.IncludeTrace ? new IchimokuReplayReport(rollSchedule is null ? "Unknown" : "Provided",
            options.StressAmbiguity ? "ExploratoryAdverseExtreme" :
                exploratory ? "ExploratoryAdverseFirst" : "Strict", broker.AmbiguousMinutes, ambiguities!,
            startUtc, previous?.CloseTimeUtc, broker.Account.BalanceUsd, equity, events!, decisions!, trades!, riskEvents!, riskSessions!,
            broker.Account.Reservation, entryPrice.HasValue)
        {
            MissingBarPolicy = allowMissingBarMinutes ? "DeclaredAbsentFlatReset" : null,
            MissingBarResets = allowMissingBarMinutes ? missingBarResets : null,
            MissingBars = allowMissingBarMinutes ? missingBars : null,
            ScheduledBreakPolicy = requireFlatAtBreak ? "RequireFlat" : null,
            ResolvedInterruptionPolicy = allowResolvedInterruptions ? "DeclaredResolvedFlat" : null,
            ResolvedInterruptions = allowResolvedInterruptions ? resolvedInterruptions : null,
            TraceStoppedAtUtc = traced ? traceAtUtc : null
        } : null;
        return new(previous?.CloseTimeUtc, traced ? traceAtUtc : null, broker.Account.BalanceUsd, equity,
            broker.Account.Reservation, entryPrice.HasValue, tradeCount, netUsd, broker.AmbiguousMinutes,
            sessionCount, drawdownTriggered, sessionCount > 0 ? lastRiskEquity : null, series, transactions, report);
    }
}
