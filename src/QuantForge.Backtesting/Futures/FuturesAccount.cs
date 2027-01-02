using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

/// <summary>Compte synthétique à une réservation. Les montants sont en USD.</summary>
public sealed class FuturesAccount(decimal initialUsd)
{
    private FuturesSizingResult? _reservation;
    private decimal? _entry;
    private bool _isLong;

    public decimal BalanceUsd { get; private set; } = initialUsd > 0
        ? initialUsd : throw new ArgumentOutOfRangeException(nameof(initialUsd));
    public decimal AvailableUsd => BalanceUsd - (_reservation?.MarginUsd ?? 0m)
        - (_reservation?.RoundTripFeesUsd ?? 0m);
    public decimal ReservedRiskUsd => _reservation?.RiskUsd ?? 0m;
    public FuturesSizingResult? Reservation => _reservation;
    internal bool IsLong => _isLong;

    public decimal EquityUsd(decimal mark)
    {
        if (mark <= 0m) throw new ArgumentOutOfRangeException(nameof(mark));
        if (_entry is null || _reservation is null) return BalanceUsd;
        var ticks = (_isLong ? mark - _entry.Value : _entry.Value - mark) / 0.25m;
        return BalanceUsd + ticks * TickValueUsd(_reservation) * _reservation.Quantity - _reservation.RoundTripFeesUsd;
    }

    private static decimal TickValueUsd(FuturesSizingResult size) => size.Contract == "ES" ? 12.5m : 1.25m;

    /// <summary>
    /// Valeur projetée en USD au cours brut reçu. EquityUsd a déjà déduit les frais aller-retour.
    /// Une réservation sans exécution ne supporte ni frais ni glissement projetés.
    /// </summary>
    internal decimal ProjectedEquityUsd(decimal mark, int exitSlippageTicks)
    {
        var equity = EquityUsd(mark);
        if (_entry is null || _reservation is null) return equity;
        ArgumentOutOfRangeException.ThrowIfNegative(exitSlippageTicks);
        return equity - exitSlippageTicks * TickValueUsd(_reservation) * _reservation.Quantity;
    }

    internal FuturesSizingResult Reserve(IchimokuSignal signal, FuturesRiskInput assumptions)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(assumptions);
        if (assumptions.EntryPrice != signal.Entry || assumptions.StopPrice != signal.Stop ||
            assumptions.IsLong != signal.IsLong)
            throw new ArgumentException("Le risque doit correspondre au signal.");
        return Reserve(assumptions);
    }

    internal FuturesSizingResult Reserve(FuturesRiskInput assumptions)
    {
        ArgumentNullException.ThrowIfNull(assumptions);
        if (_reservation is not null) throw new InvalidOperationException("Réservation déjà active.");
        if (AvailableUsd <= 0m) return new(null, 0, 0, 0, 0, "InsufficientMargin");
        var result = FuturesRisk.Size(assumptions with
        {
            AvailableMarginUsd = Math.Min(AvailableUsd, assumptions.AvailableMarginUsd)
        });
        if (result.Quantity > 0)
        {
            _reservation = result;
            _isLong = assumptions.IsLong;
        }
        return result;
    }

    internal void Fill(decimal price)
    {
        if (_reservation is null || _entry.HasValue || price <= 0 || price % 0.25m != 0)
            throw new InvalidOperationException("Exécution sans réservation valide.");
        _entry = price;
    }

    internal void Cancel()
    {
        if (_reservation is null || _entry.HasValue)
            throw new InvalidOperationException("Annulation impossible.");
        _reservation = null;
    }

    internal decimal Close(decimal price, int exitSlippageTicks)
    {
        if (_reservation is null || _entry is null || price <= 0 || price % 0.25m != 0 ||
            exitSlippageTicks < 0)
            throw new InvalidOperationException("Sortie sans position valide.");
        var ticks = (_isLong ? price - _entry.Value : _entry.Value - price) / 0.25m;
        var net = (ticks - exitSlippageTicks) * TickValueUsd(_reservation) * _reservation.Quantity
            - _reservation.RoundTripFeesUsd;
        BalanceUsd += net;
        _reservation = null;
        _entry = null;
        return net;
    }
}
