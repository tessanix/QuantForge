using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record FuturesBrokerEvent(FuturesExecutionEvent Execution, decimal? FillPrice, decimal? NetUsd, decimal? SameBarEntryPrice = null);

/// <summary>Simulation à une position ES ou MES. Marge, frais et glissement sont hypothétiques.</summary>
public sealed class FuturesBroker(
    decimal initialUsd,
    int exitSlippageTicks,
    bool conservativeIntrabar = false,
    bool stressAmbiguity = false
) {
    private readonly FuturesExecution _execution = new(conservativeIntrabar, stressAmbiguity);
    public FuturesAccount Account { get; } = new(initialUsd);
    private bool _manualSuspension;
    private bool _riskBlocked;
    public bool Suspended => _manualSuspension || _riskBlocked;
    public int AmbiguousMinutes => _execution.AmbiguousMinutes;
    public string? AmbiguityReason => _execution.AmbiguityReason;
    public bool HasOpenPosition => _execution.HasPosition;
    public bool HasPendingOrder => _execution.HasOrder;
    internal (decimal? PendingEntry, decimal? Stop, decimal? Target) DiagnosticLevels => _execution.DiagnosticLevels;

    /// <summary>Valeur au dernier prix reçu, frais et glissement de sortie projetés inclus.</summary>
    public decimal ProjectedEquityUsd(decimal mark)
    {
        var equity = Account.EquityUsd(mark);
        if (!_execution.HasPosition) return equity;
        var position = Account.Reservation!;
        var tickValue = position.Contract == "ES" ? 12.5m : 1.25m;
        return equity - exitSlippageTicks * tickValue * position.Quantity;
    }

    public FuturesSizingResult Submit(
        IchimokuSignal signal,
        FuturesRiskInput assumptions,
        DateTimeOffset decisionTime,
        DateTimeOffset expiryTime,
        DateTimeOffset liquidationBarStart
    ) {
        if (Suspended) return new(null, 0, 0, 0, 0, "Suspended");
        if (exitSlippageTicks < 0 || assumptions.ExitSlippageTicks != exitSlippageTicks)
            throw new ArgumentException("Glissement incohérent.");
        var sizing = Account.Reserve(signal, assumptions);
        if (sizing.Quantity == 0) return sizing;
        try { _execution.Submit(signal, decisionTime, expiryTime, liquidationBarStart); }
        catch { Account.Cancel(); throw; }
        return sizing;
    }

    public void Suspend()
    {
        _manualSuspension = true;
        SetEntryBlocked(true);
    }

    /// <summary>La levée du blocage doit suivre la décision du moniteur de risque.</summary>
    internal void SetEntryBlocked(bool blocked)
    {
        if (blocked && _execution.HasOrder)
        {
            _execution.CancelPending();
            Account.Cancel();
        }
        _riskBlocked = blocked;
    }

    public FuturesBrokerEvent? Observe(
        Candle bar,
        DateTimeOffset decisionTime,
        decimal previousClose,
        decimal tenkan,
        bool? highBeforeLow
    ) {
        var result = _execution.Observe(bar, decisionTime, previousClose, tenkan, highBeforeLow);
        decimal? net = null;
        decimal? fill = result?.Price;
        if (result?.Kind == "Filled") Account.Fill(result.Price!.Value);
        else if (result?.Kind == "Expired") Account.Cancel();
        else if (result?.Kind == "Closed")
        {
            if (_execution.SameBarEntryPrice is { } sameBarEntry) Account.Fill(sameBarEntry);
            var grossPrice = result.Price!.Value;
            fill = grossPrice + (Account.IsLong ? -1 : 1) * exitSlippageTicks * 0.25m;
            net = Account.Close(grossPrice, exitSlippageTicks);
        }
        return result is null ? null : new(result, fill, net, _execution.SameBarEntryPrice);
    }
}
