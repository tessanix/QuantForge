using QuantForge.Core.Market;

namespace QuantForge.Backtesting;

public sealed record IctExitEvent(string Reason, DateTimeOffset AtUtc, decimal Price);

/// <summary>
/// Protection exploratoire ICT ES sur une position déjà exécutée. Prix en points ES ;
/// frais, slippage, quantité et réservations restent à la charge du moteur appelant.
/// Les ajustements d'une minute reçue ne prennent effet qu'à la prochaine ouverture observée.
/// </summary>
public sealed class IctPositionExit
{
    private const decimal Tick = 0.25m;
    private readonly decimal _entry;
    private readonly decimal _target;
    private readonly bool _isLong;
    private readonly bool _protectAtOneR;
    private readonly DateTimeOffset _liquidationAtUtc;
    private readonly Instrument _instrument;
    private DateTimeOffset _expectedOpenUtc;
    private DateTimeOffset? _activeOpenUtc;
    private DateTimeOffset? _lastDecisionUtc;
    private decimal _openingPrice;
    private bool _protected;

    public decimal Stop { get; private set; }
    public bool IsClosed { get; private set; }

    public IctPositionExit(
        Instrument instrument,
        bool isLong,
        decimal entry,
        decimal stop,
        decimal target,
        bool protectAtOneR,
        DateTimeOffset entryAtUtc,
        DateTimeOffset liquidationAtUtc
    ) {
        ArgumentNullException.ThrowIfNull(instrument);
        if (instrument.Symbol != "ES" || instrument.TickSize != Tick ||
            entry <= 0 || stop <= 0 || target <= 0 || entry % Tick != 0 || stop % Tick != 0 || target % Tick != 0 ||
            (isLong ? stop >= entry || target <= entry : stop <= entry || target >= entry))
            throw new ArgumentException("Instrument ou niveaux de protection invalides.");
        if (protectAtOneR && Math.Abs(target - entry) != Math.Abs(entry - stop))
            throw new ArgumentException("La protection ICT est réservée à une cible 1R.");
        if (entryAtUtc.UtcTicks % TimeSpan.TicksPerMinute != 0 ||
            liquidationAtUtc.UtcTicks % TimeSpan.TicksPerMinute != 0 || liquidationAtUtc <= entryAtUtc)
            throw new ArgumentException("Horaires de position ou de liquidation invalides.");
        _instrument = instrument;
        _isLong = isLong;
        _entry = entry;
        Stop = stop;
        _target = target;
        _protectAtOneR = protectAtOneR;
        _expectedOpenUtc = entryAtUtc.ToUniversalTime();
        _liquidationAtUtc = liquidationAtUtc.ToUniversalTime();
    }

    /// <summary>Décale l'ouverture attendue après une lacune déclarée, sans toucher aux protections.</summary>
    internal void ResumeAfterGap(DateTimeOffset nextOpenUtc)
    {
        nextOpenUtc = nextOpenUtc.ToUniversalTime();
        if (IsClosed || _activeOpenUtc.HasValue || !_lastDecisionUtc.HasValue ||
            nextOpenUtc <= _expectedOpenUtc || nextOpenUtc.UtcTicks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("Reprise ICT hors séquence.", nameof(nextOpenUtc));
        if (nextOpenUtc > _liquidationAtUtc) throw new InvalidOperationException("Liquidation manquée.");
        _expectedOpenUtc = nextOpenUtc;
    }

    /// <summary>Premier prix observé de la minute ; la liquidation a priorité à son heure prévue.</summary>
    public IctExitEvent? ObserveOpen(DateTimeOffset atUtc, decimal price)
    {
        atUtc = atUtc.ToUniversalTime();
        if (IsClosed || _activeOpenUtc.HasValue || atUtc != _expectedOpenUtc ||
            (_lastDecisionUtc.HasValue && atUtc < _lastDecisionUtc.Value) || price <= 0 || price % Tick != 0)
            throw new ArgumentException("Ouverture manquante, tardive ou invalide.");
        if (atUtc > _liquidationAtUtc) throw new InvalidOperationException("Liquidation manquée.");
        if (atUtc == _liquidationAtUtc) return Close("SessionEnd", atUtc, price);
        if (ReachedStop(price)) return Close("Stop", atUtc, price);
        if (ReachedTarget(price)) return Close("Target", atUtc, price);
        _activeOpenUtc = atUtc;
        _openingPrice = price;
        return null;
    }

    /// <summary>
    /// Bougie reçue immédiatement à sa clôture ; si stop et cible sont touchés, leur ordre doit être attesté.
    /// Les touches sont datées à réception et exécutées aux seuils : ce sont des hypothèses simulées.
    /// </summary>
    public IctExitEvent? ObserveMinute(Candle bar, DateTimeOffset decisionTime, bool? highBeforeLow = null)
    {
        ArgumentNullException.ThrowIfNull(bar);
        decisionTime = decisionTime.ToUniversalTime();
        if (IsClosed || !_activeOpenUtc.HasValue || bar.Instrument != _instrument ||
            bar.OpenTimeUtc != _activeOpenUtc.Value || bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) ||
            bar.Open != _openingPrice || !bar.IsAvailableAt(decisionTime) || decisionTime != bar.CloseTimeUtc ||
            bar.Open % Tick != 0 || bar.High % Tick != 0 || bar.Low % Tick != 0 || bar.Close % Tick != 0 ||
            (_lastDecisionUtc.HasValue && decisionTime < _lastDecisionUtc.Value))
            throw new ArgumentException("Minute indisponible, hors séquence ou incohérente.");
        if (bar.CloseTimeUtc > _liquidationAtUtc)
            throw new InvalidOperationException("Minute traversant la liquidation prévue.");
        var stopHit = ReachedStop(_isLong ? bar.Low : bar.High);
        var targetHit = ReachedTarget(_isLong ? bar.High : bar.Low);
        if (stopHit && targetHit && highBeforeLow is null)
            throw new InvalidOperationException("Ordre intraminute du stop et de la cible inconnu.");
        if (stopHit && targetHit)
        {
            var targetFirst = highBeforeLow == _isLong;
            return Close(targetFirst ? "Target" : "Stop", decisionTime, targetFirst ? _target : Stop);
        }
        if (stopHit) return Close("Stop", decisionTime, Stop);
        if (targetHit) return Close("Target", decisionTime, _target);
        if (_protectAtOneR && !_protected &&
            (_isLong ? bar.High - _entry : _entry - bar.Low) > 0.7m * Math.Abs(_target - _entry))
        {
            var candidate = _entry + (_isLong ? 1 : -1) * 0.2m * Math.Abs(_target - _entry);
            candidate = (_isLong ? decimal.Floor(candidate / Tick) : decimal.Ceiling(candidate / Tick)) * Tick;
            if (_isLong ? candidate > Stop : candidate < Stop) Stop = candidate;
            _protected = true;
        }
        _activeOpenUtc = null;
        _expectedOpenUtc = bar.CloseTimeUtc;
        _lastDecisionUtc = decisionTime;
        return null;
    }

    private bool ReachedStop(decimal price) => _isLong ? price <= Stop : price >= Stop;
    private bool ReachedTarget(decimal price) => _isLong ? price >= _target : price <= _target;

    private IctExitEvent Close(string reason, DateTimeOffset atUtc, decimal price)
    {
        IsClosed = true;
        return new(reason, atUtc, price);
    }
}
