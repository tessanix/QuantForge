using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record IchimokuFuturesExecutionEvent(string Kind, DateTimeOffset AtUtc, decimal? Price, string? Reason);

/// <summary>
/// Un ordre et une position à la fois sur le flux ES. Le risque, la quantité, les frais et la marge
/// sont administrés par l'appelant. Prix en points, pas de 0,25. Ordre limite intégral, sans glissement.
/// Un ordre expire à la borne exclue. Les ambiguïtés intraminute bloquent le rejeu par défaut.
/// </summary>
public sealed class IchimokuFuturesExecution(bool conservativeIntrabar = false, bool stressAmbiguity = false)
{
    private IchimokuSignal? _order;
    private IchimokuExit? _exit;
    private DateTimeOffset _submitted;
    private DateTimeOffset _expiry;
    private DateTimeOffset _liquidation;
    private DateTimeOffset? _lastEnd;
    private DateTimeOffset? _lastDecision;
    private bool _isLong;

    public bool HasOrder => _order is not null;
    public bool HasPosition => _exit is not null;
    // Niveaux théoriques uniquement : ni cours exécutable ni preuve de remplissage.
    internal (decimal? PendingEntry, decimal? Stop, decimal? Target) DiagnosticLevels =>
        (_order?.Entry, _exit?.Stop ?? _order?.Stop, _exit?.Target ?? _order?.Target);
    public int AmbiguousMinutes { get; private set; }
    public string? AmbiguityReason { get; private set; }
    /// <summary>Prix d'entrée à comptabiliser avant la sortie Closed de la même observation.</summary>
    public decimal? SameBarEntryPrice { get; private set; }

    public void CancelPending()
    {
        if (_order is null) throw new InvalidOperationException("Aucun ordre en attente.");
        _order = null;
    }

    public void Submit(
        IchimokuSignal signal,
        DateTimeOffset decisionTime,
        DateTimeOffset expiryTime,
        DateTimeOffset liquidationBarStart
    ) {
        ArgumentNullException.ThrowIfNull(signal);
        if (HasOrder || HasPosition) throw new InvalidOperationException("Une position ou un ordre existe déjà.");
        if (expiryTime <= decisionTime || liquidationBarStart < decisionTime ||
            signal.Entry <= 0 || signal.Stop <= 0 || signal.Target <= 0 ||
            signal.Entry % 0.25m != 0 || signal.Stop % 0.25m != 0 || signal.Target % 0.25m != 0 ||
            (signal.IsLong ? signal.Stop >= signal.Entry || signal.Target <= signal.Entry :
                signal.Stop <= signal.Entry || signal.Target >= signal.Entry))
            throw new ArgumentException("Ordre ou échéances invalides.");
        if ((_lastEnd.HasValue && decisionTime < _lastEnd.Value) ||
            (_lastDecision.HasValue && decisionTime < _lastDecision.Value))
            throw new ArgumentException("Décision antérieure aux observations.");
        _order = signal;
        _lastDecision = decisionTime;
        _submitted = decisionTime;
        _expiry = expiryTime;
        _liquidation = liquidationBarStart;
    }

    public IchimokuFuturesExecutionEvent? Observe(
        Candle bar,
        DateTimeOffset decisionTime,
        decimal previousClose,
        decimal tenkan,
        bool? highBeforeLow
    ) {
        ArgumentNullException.ThrowIfNull(bar);
        SameBarEntryPrice = null;
        AmbiguityReason = null;
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) || !bar.IsAvailableAt(decisionTime) ||
            (_lastEnd.HasValue && bar.OpenTimeUtc < _lastEnd.Value) ||
            (_lastDecision.HasValue && decisionTime < _lastDecision.Value))
            throw new ArgumentException("Minute ES invalide ou indisponible.");

        if (_order is { } order)
        {
            if (bar.OpenTimeUtc < _submitted) throw new ArgumentException("Bougie antérieure à la décision.");
            if (bar.OpenTimeUtc >= _expiry || bar.OpenTimeUtc >= _liquidation)
            {
                _order = null;
                _lastEnd = bar.CloseTimeUtc;
                _lastDecision = decisionTime;
                return new("Expired", decisionTime, null, "OrderExpired");
            }
            if (bar.CloseTimeUtc > _expiry || bar.CloseTimeUtc > _liquidation)
                throw new InvalidOperationException("La minute chevauche une échéance.");
            var touched = order.OffsetTicks == 0 || (order.IsLong ? bar.Low <= order.Entry : bar.High >= order.Entry);
            if (!touched) { _lastEnd = bar.CloseTimeUtc; _lastDecision = decisionTime; return null; }
            var atOpen = order.OffsetTicks == 0 || (order.IsLong ? bar.Open <= order.Entry : bar.Open >= order.Entry);
            var price = atOpen ? bar.Open : order.Entry;
            var shift = order.OffsetTicks == 0 ? price - order.Entry : 0m;
            var stop = order.Stop + shift;
            var target = order.Target + shift;
            var stopHit = order.IsLong ? bar.Low <= stop : bar.High >= stop;
            var targetHit = order.IsLong ? bar.High >= target : bar.Low <= target;
            if ((stopHit || targetHit) && !conservativeIntrabar)
                throw new InvalidOperationException("Entrée et protection dans la même minute : ordre inconnu.");
            if (price % 0.25m != 0 || stop <= 0 || target <= 0)
                throw new InvalidOperationException("Ouverture incompatible avec les niveaux de protection.");
            if (stopHit || targetHit)
            {
                AmbiguousMinutes++;
                AmbiguityReason = "EntryAndProtection";
                if (stressAmbiguity)
                {
                    SameBarEntryPrice = order.OffsetTicks == 0 ? price : order.Entry;
                    _order = null;
                    _lastEnd = bar.CloseTimeUtc;
                    _lastDecision = decisionTime;
                    return new("Closed", decisionTime, order.IsLong ? bar.Low : bar.High, "AmbiguousStress");
                }
                // Une limite touchée en séance peut avoir été exécutée après l'extrême favorable.
                var targetAfterEntry = atOpen || (order.IsLong ? bar.Close >= target : bar.Close <= target);
                if (stopHit || targetAfterEntry)
                {
                    var gapThroughStop = order.IsLong ? price <= stop : price >= stop;
                    SameBarEntryPrice = gapThroughStop ? order.Entry : price;
                    var exitPrice = gapThroughStop ? bar.Open : stopHit ? stop : target;
                    _order = null;
                    _lastEnd = bar.CloseTimeUtc;
                    _lastDecision = decisionTime;
                    return new("Closed", decisionTime, exitPrice, stopHit ? "Stop" : "Target");
                }
            }
            _exit = new IchimokuExit(price, stop, target, _liquidation);
            _isLong = order.IsLong;
            _order = null;
            _lastEnd = bar.CloseTimeUtc;
            _lastDecision = decisionTime;
            return new("Filled", decisionTime, price, null);
        }

        if (_exit is null) { _lastEnd = bar.CloseTimeUtc; _lastDecision = decisionTime; return null; }
        if (conservativeIntrabar && bar.OpenTimeUtc > _liquidation)
        {
            var price = (_isLong ? decimal.Floor(bar.Open / 0.25m) : decimal.Ceiling(bar.Open / 0.25m)) * 0.25m;
            _exit = null;
            _lastEnd = bar.CloseTimeUtc;
            _lastDecision = decisionTime;
            return new("Closed", decisionTime, price, "LateLiquidation");
        }
        var oldTarget = _exit.Target;
        var reason = _exit.Observe(bar, decisionTime, previousClose, tenkan, highBeforeLow, conservativeIntrabar);
        if (_exit.UsedIntrabarAssumption)
        {
            AmbiguousMinutes++;
            AmbiguityReason = "OpenPositionIntrabarOrder";
            if (stressAmbiguity)
            {
                var stressedPrice = _isLong ? decimal.Floor(bar.Low / 0.25m) * 0.25m :
                    decimal.Ceiling(bar.High / 0.25m) * 0.25m;
                _exit = null;
                _lastEnd = bar.CloseTimeUtc;
                _lastDecision = decisionTime;
                return new("Closed", decisionTime, stressedPrice, "AmbiguousStress");
            }
        }
        _lastEnd = bar.CloseTimeUtc;
        _lastDecision = decisionTime;
        if (reason is null) return null;
        var isLong = _isLong;
        var priceOut = reason == IchimokuExitReason.SessionEnd ? bar.Close :
            reason == IchimokuExitReason.Target ? (isLong ? Math.Max(bar.Open, oldTarget) : Math.Min(bar.Open, oldTarget)) :
            _exit.UsedIntrabarAssumption ? _exit.Stop :
            isLong ? Math.Min(bar.Open, _exit.Stop) : Math.Max(bar.Open, _exit.Stop);
        // Arrondi défavorable au tick des futures, notamment après déplacement du stop.
        priceOut = (isLong ? decimal.Floor(priceOut / 0.25m) : decimal.Ceiling(priceOut / 0.25m)) * 0.25m;
        _exit = null;
        return new("Closed", decisionTime, priceOut, reason.ToString());
    }
}
