using QuantForge.Core.Market;
using QuantForge.Core.Risk;

namespace QuantForge.Backtesting;

/// <summary>Ordre hypothétique ICT : distances et prix en points ES, budgets et frais en USD.</summary>
public sealed record IctFuturesOrder(
    FuturesRiskInput Risk,
    int TargetMultiple,
    DateTimeOffset DecisionTimeUtc,
    DateTimeOffset ExpiryTimeUtc,
    DateTimeOffset LiquidationTimeUtc);

public sealed record IctFuturesBrokerEvent(
    string Kind,
    DateTimeOffset AtUtc,
    decimal? Price,
    decimal? NetUsd,
    string? Reason,
    FuturesSizingResult? Sizing);

/// <summary>Limites en USD ; le seuil de drawdown est fractionnaire et reste distinct du verrou manuel.</summary>
public sealed record IctRiskLimits(
    decimal DailyLossUsd,
    decimal WeeklyLossUsd,
    decimal DrawdownFraction,
    bool DrawdownLimitEnabled = true);

public sealed record IctRiskEvent(
    DateTimeOffset AtUtc,
    DateOnly SessionDate,
    decimal ProjectedEquityUsd,
    string? Reason,
    bool PendingOrderCancelled);

/// <summary>
/// Compte ICT exploratoire à une position. L'ordre est dimensionné et admis au premier prix
/// ponctuel observé strictement après la décision ; l'exécution intégrale à ce prix est hypothétique.
/// Aucun compte réel, coût, marge, liquidité ou risque de gap n'est garanti par cette simulation.
/// Sans options de risque, aucun moniteur ne fonctionne ; DrawdownLimitEnabled=false conserve les autres limites.
/// Le risque observe les ouvertures et clôtures reçues ainsi que les sorties, pas les creux latents intraminute.
/// </summary>
public sealed class IctFuturesBroker
{
    private const decimal Tick = 0.25m;
    private readonly Instrument _instrument;
    private readonly int _exitSlippageTicks;
    private IctFuturesOrder? _pending;
    private IctPositionExit? _position;
    private DateTimeOffset? _lastAt;
    private readonly LossLimitMonitor? _monitor;
    private readonly List<IctRiskEvent>? _riskEvents;
    private DateOnly? _sessionDate;
    private bool _manualSuspended;
    private string? _riskBlockReason;

    public FuturesAccount Account { get; }
    public bool HasPendingOrder => _pending is not null;
    public bool HasOpenPosition => _position is not null;
    public decimal? ActiveStop => _position?.Stop;
    public bool Suspended => _manualSuspended || _riskBlockReason is not null;
    public string? RiskBlockReason => _riskBlockReason;
    public IReadOnlyList<IctRiskEvent> RiskEvents => _riskEvents is null ? [] : _riskEvents.AsReadOnly();
    internal bool DrawdownTriggered { get; private set; }

    public IctFuturesBroker(
        Instrument instrument,
        decimal initialUsd,
        int exitSlippageTicks,
        IctRiskLimits? riskLimits = null
    ) : this(instrument, initialUsd, exitSlippageTicks, riskLimits, true) { }

    internal IctFuturesBroker(
        Instrument instrument,
        decimal initialUsd,
        int exitSlippageTicks,
        IctRiskLimits? riskLimits,
        bool includeTrace
    ) {
        ArgumentNullException.ThrowIfNull(instrument);
        if (instrument.Symbol != "ES" || instrument.TickSize != Tick || exitSlippageTicks < 0)
            throw new ArgumentException("Instrument ou glissement ICT invalide.");
        _instrument = instrument;
        _exitSlippageTicks = exitSlippageTicks;
        if (includeTrace) _riskEvents = [];
        Account = new FuturesAccount(initialUsd);
        if (riskLimits is not null)
            _monitor = new LossLimitMonitor(initialUsd, 1, riskLimits.DailyLossUsd, riskLimits.WeeklyLossUsd,
                riskLimits.DrawdownFraction, riskLimits.DrawdownLimitEnabled);
    }

    /// <summary>La date de séance et sa chronologie proviennent du calendrier futures de l'appelant.</summary>
    public void BeginSession(DateOnly sessionDate, DateTimeOffset atUtc, decimal? observedMark = null)
    {
        if (_monitor is null) throw new InvalidOperationException("Moniteur de risque absent.");
        atUtc = atUtc.ToUniversalTime();
        if ((_lastAt.HasValue && atUtc < _lastAt.Value) ||
            (_sessionDate.HasValue && sessionDate < _sessionDate.Value) ||
            (_sessionDate.HasValue && sessionDate != _sessionDate.Value && (HasOpenPosition || HasPendingOrder)) ||
            (HasOpenPosition && observedMark is null) ||
            (observedMark.HasValue && (observedMark <= 0 || observedMark % Tick != 0)))
            throw new ArgumentException("Séance, chronologie ou cours observé invalide.");
        var equity = observedMark.HasValue ? ProjectedEquityUsd(observedMark.Value) : Account.BalanceUsd;
        _monitor.BeginDay(sessionDate, equity);
        _sessionDate = sessionDate;
        _lastAt = atUtc;
        ApplyRisk(_monitor.Observe(equity), equity, atUtc, forceEvent: true);
    }

    /// <summary>Frais aller-retour et glissement de sortie projetés, en USD, sans garantie de réalisation.</summary>
    public decimal ProjectedEquityUsd(decimal mark)
    {
        if (mark <= 0 || mark % Tick != 0) throw new ArgumentException("Cours ES invalide.", nameof(mark));
        return Account.ProjectedEquityUsd(mark, _exitSlippageTicks);
    }

    /// <summary>Retourne Suspended en cas de refus, null si l'ordre est accepté en attente.</summary>
    public string? Submit(IctFuturesOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(order.Risk);
        if (_monitor is not null && _sessionDate is null)
            throw new InvalidOperationException("Séance de risque non initialisée.");
        if (Suspended) return "Suspended";
        if (HasPendingOrder || HasOpenPosition) throw new InvalidOperationException("Engagement déjà actif.");
        if (order.TargetMultiple is not (1 or 3) || order.Risk.ExitSlippageTicks != _exitSlippageTicks ||
            order.ExpiryTimeUtc <= order.DecisionTimeUtc || order.LiquidationTimeUtc <= order.DecisionTimeUtc ||
            (_lastAt.HasValue && order.DecisionTimeUtc < _lastAt.Value))
            throw new ArgumentException("Paramètres ou chronologie ICT invalides.");
        _ = FuturesRisk.Size(order.Risk); // Valide les unités et les hypothèses, sans réserver à ce prix.
        _pending = order;
        _lastAt = order.DecisionTimeUtc.ToUniversalTime();
        return null;
    }

    /// <summary>Bloque les entrées et annule l'ordre en attente, sans bloquer les sorties de protection.</summary>
    public void Suspend()
    {
        _manualSuspended = true;
        _pending = null;
    }

    /// <summary>
    /// À la première ouverture observée après une lacune, avant ObserveOpen au même instant.
    /// Aucun prix ni franchissement n'est déduit des minutes absentes. Une entrée en attente
    /// n'a pas encore réservé de marge ni de risque. La position garde sa réservation.
    /// </summary>
    public IctFuturesBrokerEvent? HandleGap(DateTimeOffset detectedAtUtc)
    {
        detectedAtUtc = detectedAtUtc.ToUniversalTime();
        EnsureRiskSession();
        if (detectedAtUtc.UtcTicks % TimeSpan.TicksPerMinute != 0 ||
            (_lastAt.HasValue && detectedAtUtc <= _lastAt.Value))
            throw new ArgumentException("Détection de lacune ICT hors séquence.", nameof(detectedAtUtc));
        _position?.ResumeAfterGap(detectedAtUtc);
        _lastAt = detectedAtUtc;
        if (_pending is null) return null;
        _pending = null;
        return new("Cancelled", detectedAtUtc, null, null, "MissingMinute", null);
    }

    public IctFuturesBrokerEvent? ObserveOpen(DateTimeOffset atUtc, decimal price)
    {
        atUtc = atUtc.ToUniversalTime();
        EnsureRiskSession();
        if (_lastAt.HasValue && atUtc < _lastAt.Value) throw new ArgumentException("Observation antérieure.");
        if (price <= 0 || price % Tick != 0 || atUtc.UtcTicks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("Prix ou ouverture minute invalide.");
        if (_position is not null)
        {
            ValidateLongExitPrice(price);
            var exit = _position.ObserveOpen(atUtc, price);
            _lastAt = atUtc;
            if (exit is not null) return Close(exit);
            ObserveRisk(price, atUtc);
            return null;
        }
        if (_pending is not { } order) { _lastAt = atUtc; return null; }
        if (atUtc <= order.DecisionTimeUtc) throw new ArgumentException("Entrée non postérieure à la décision reçue.");
        if (atUtc >= order.ExpiryTimeUtc || atUtc >= order.LiquidationTimeUtc)
        {
            _pending = null;
            _lastAt = atUtc;
            return new("Expired", atUtc, null, null, "OrderExpired", null);
        }
        var distance = Math.Abs(order.Risk.EntryPrice - order.Risk.StopPrice);
        var sign = order.Risk.IsLong ? 1 : -1;
        var stop = price - sign * distance;
        var target = price + sign * order.TargetMultiple * distance;
        var position = new IctPositionExit(_instrument, order.Risk.IsLong, price, stop, target,
            order.TargetMultiple == 1, atUtc, order.LiquidationTimeUtc);
        var assumptions = order.Risk with { EntryPrice = price, StopPrice = stop };
        var sizing = Account.Reserve(assumptions);
        _pending = null;
        _lastAt = atUtc;
        if (sizing.Quantity == 0) return new("Rejected", atUtc, null, null, sizing.Refusal, sizing);
        Account.Fill(price);
        _position = position;
        if (position.ObserveOpen(atUtc, price) is not null)
            throw new InvalidOperationException("Niveaux ICT incompatibles avec l'entrée.");
        ObserveRisk(price, atUtc);
        return new("Filled", atUtc, price, null, null, sizing);
    }

    public IctFuturesBrokerEvent? ObserveMinute(Candle bar, DateTimeOffset decisionTime, bool? highBeforeLow = null)
    {
        if (_position is null) throw new InvalidOperationException("Aucune position ICT ouverte.");
        ArgumentNullException.ThrowIfNull(bar);
        if ((_lastAt.HasValue && decisionTime < _lastAt.Value) || !bar.IsAvailableAt(decisionTime) ||
            decisionTime != bar.CloseTimeUtc || bar.Instrument != _instrument ||
            bar.Open % Tick != 0 || bar.High % Tick != 0 || bar.Low % Tick != 0 || bar.Close % Tick != 0)
            throw new ArgumentException("Minute ICT indisponible ou invalide.");
        ValidateLongExitPrice(bar.Low);
        var previousStop = _position.Stop;
        var exit = _position.ObserveMinute(bar, decisionTime, highBeforeLow);
        _lastAt = decisionTime.ToUniversalTime();
        if (exit is not null) return Close(exit);
        ObserveRisk(bar.Close, decisionTime);
        return _position.Stop == previousStop ? null :
            new("StopAdjusted", bar.CloseTimeUtc, _position.Stop, null, "EffectiveNextOpen", null);
    }

    // Refuser avant toute mutation si le scénario ne peut pas produire un prix de vente valide.
    private void ValidateLongExitPrice(decimal minimumPrice)
    {
        if (Account.IsLong && minimumPrice - _exitSlippageTicks * Tick <= 0)
            throw new InvalidOperationException("Prix de sortie potentiel incompatible avec le glissement.");
    }
    private IctFuturesBrokerEvent Close(IctExitEvent exit)
    {
        var sign = Account.IsLong ? -1 : 1;
        var fill = exit.Price + sign * _exitSlippageTicks * Tick;
        if (fill <= 0) throw new InvalidOperationException("Prix de sortie après glissement invalide.");
        var net = Account.Close(exit.Price, _exitSlippageTicks);
        _position = null;
        ObserveRisk(exit.Price, exit.AtUtc);
        return new("Closed", exit.AtUtc, fill, net, exit.Reason, null);
    }

    private void EnsureRiskSession()
    {
        if (_monitor is not null && _sessionDate is null)
            throw new InvalidOperationException("Séance de risque non initialisée.");
    }

    private void ObserveRisk(decimal mark, DateTimeOffset atUtc)
    {
        if (_monitor is null) return;
        var equity = ProjectedEquityUsd(mark);
        ApplyRisk(_monitor.Observe(equity), equity, atUtc.ToUniversalTime());
    }

    private void ApplyRisk(string? reason, decimal equity, DateTimeOffset atUtc, bool forceEvent = false)
    {
        var cancelled = reason is not null && _pending is not null;
        if (cancelled) _pending = null;
        if (forceEvent || cancelled || reason != _riskBlockReason)
        {
            DrawdownTriggered |= reason == "DrawdownLimit";
            _riskEvents?.Add(new IctRiskEvent(atUtc, _sessionDate!.Value, equity, reason, cancelled));
        }
        _riskBlockReason = reason;
    }
}
