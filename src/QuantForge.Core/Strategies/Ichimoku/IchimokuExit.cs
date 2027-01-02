using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

public enum IchimokuExitReason { Stop, Target, SessionEnd }

/// <summary>
/// ES 53, une instance par position exécutée. Niveaux théoriques en points, sans arrondi,
/// frais ni exécution. Le calendrier appelant traduit le début de la minute de liquidation en UTC.
/// </summary>
public sealed class IchimokuExit
{
    private static readonly (decimal Threshold, decimal Factor)[] _steps =
        [(0.5m, -0.7m), (0.7m, -0.2m), (0.8m, 0.1m), (0.95m, 0.5m)];

    private readonly decimal _entry;
    private readonly int _direction;
    private readonly DateTimeOffset _liquidationBarStartUtc;
    private DateTimeOffset? _lastEnd;
    private Instrument? _instrument;
    private bool _nearStop;
    private bool _protected;
    private bool _canExtend;
    private int _crossings;
    private int _extensions;
    private int _step;

    public decimal Stop { get; private set; }
    public decimal Target { get; private set; }
    public IchimokuExitReason? Reason { get; private set; }
    public bool UsedIntrabarAssumption { get; private set; }

    public IchimokuExit(
        decimal entry,
        decimal stop,
        decimal target,
        DateTimeOffset liquidationBarStartUtc
    ) {
        if (Math.Min(stop, target) <= 0 || entry <= Math.Min(stop, target) || entry >= Math.Max(stop, target))
            throw new ArgumentException("Le stop et la cible doivent encadrer le prix d’entrée.");

        _entry = entry;
        Stop = stop;
        Target = target;
        _direction = target > entry ? 1 : -1;
        _liquidationBarStartUtc = liquidationBarStartUtc;
    }

    // Distances positives dans le sens favorable, pour les deux sens de position.
    private decimal Distance(decimal price) => _direction * (price - _entry);

    /// <summary>
    /// Fournir chaque minute complète après exécution et l’ordre observé de ses extrêmes.
    /// Le premier franchissement réel reste inconnu lorsqu’on ne dispose que de ces extrêmes.
    /// </summary>
    public IchimokuExitReason? Observe(
        Candle bar,
        DateTimeOffset decisionTime,
        decimal previousClose,
        decimal tenkan,
        bool? highBeforeLow,
        bool conservativeIntrabar = false
    ) {
        if (Reason.HasValue)
            throw new InvalidOperationException("La sortie a déjà été signalée.");
        if (!bar.IsAvailableAt(decisionTime) || bar.CloseTimeUtc - bar.OpenTimeUtc != TimeSpan.FromMinutes(1)
            || bar.OpenTimeUtc < _lastEnd || bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m
            || (_instrument != null && bar.Instrument != _instrument))
            throw new ArgumentException("Minute indisponible, hors séquence ou incompatible avec ES 53.", nameof(bar));

        UsedIntrabarAssumption = false;
        var best = Distance(_direction > 0 ? bar.High : bar.Low);
        var worst = Distance(_direction > 0 ? bar.Low : bar.High);

        // À l’ouverture, les niveaux précédents s’appliquent même en cas de gap.
        if (Distance(bar.Open) <= Distance(Stop)) return Reason = IchimokuExitReason.Stop;
        if (Distance(bar.Open) >= Distance(Target)) return Reason = IchimokuExitReason.Target;
        if (highBeforeLow is null && ((best >= Distance(Target) && worst <= Distance(Stop))
            || (_extensions >= 4 && _step < _steps.Length && best > _steps[_step].Threshold * Distance(Target))))
        {
            if (!conservativeIntrabar)
                throw new InvalidOperationException("Ordre des extrêmes requis pour départager les sorties ou déplacer le stop.");
            // L'extrême adverse précède tout déplacement favorable du stop.
            UsedIntrabarAssumption = true;
        }

        _instrument = bar.Instrument;
        _lastEnd = bar.CloseTimeUtc;
        var favorableFirst = highBeforeLow == (_direction > 0);
        if (!favorableFirst && CheckStop(worst)) return Reason = IchimokuExitReason.Stop;
        AdvanceStop(best);
        if (best >= Distance(Target)) return Reason = IchimokuExitReason.Target;
        if (favorableFirst && CheckStop(worst)) return Reason = IchimokuExitReason.Stop;

        var close = Distance(bar.Close);
        if (UsedIntrabarAssumption && close <= Distance(Stop)) return Reason = IchimokuExitReason.Stop;
        if (_nearStop && !_protected && close > 0.2m * Distance(Target))
        {
            Stop = _entry + 0.2m * (Target - _entry);
            _protected = true;
        }

        var open = Distance(bar.Open);
        if (close > 0 && Math.Min(open, Distance(previousClose)) < Distance(tenkan) && Distance(tenkan) < close)
        {
            _crossings++;
            _canExtend = true;
        }

        if (_canExtend && _crossings < 5 && close > 0 && close > open && best >= 0.6m * Distance(Target))
        {
            Target += _direction * 7 * bar.Instrument.TickSize;
            _extensions++;
            _canExtend = false;
        }

        if (bar.OpenTimeUtc >= _liquidationBarStartUtc) Reason = IchimokuExitReason.SessionEnd;
        return Reason;
    }

    private bool CheckStop(decimal worst)
    {
        if (worst <= Distance(Stop)) return true;
        if (worst < -0.75m * Math.Abs(Stop - _entry)) _nearStop = true;
        return false;
    }

    private void AdvanceStop(decimal best)
    {
        if (_extensions < 4) return;
        while (_step < _steps.Length && best > _steps[_step].Threshold * Distance(Target))
        {
            var factor = _steps[_step++].Factor;
            if (_protected && factor <= 0.2m) continue;
            Stop = factor < 0
                ? _entry + Math.Abs(factor) * (Stop - _entry)
                : _entry + factor * (Target - _entry);
        }
    }
}
