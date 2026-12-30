using QuantForge.Core.Strategies;

namespace QuantForge.Core;

public sealed record Reservation(bool Approved, string Reason, SizingResult Size);

// One session, fixed FX. Fees for both legs are charged on entry.
// Close simulates a full fill on both legs. Cancel means no fill.
// Receipts stay unavailable until the next session's settled balance is supplied.
public sealed class RiskBook
{
    private readonly Dictionary<string, Decision> _decisions = new(StringComparer.Ordinal);
    private readonly decimal _fx;
    private readonly Lock _gate = new();
    private readonly OpeningRangeBreakoutSettings _settings;
    private decimal _available, _unsettled, _riskUsd;

    public RiskBook(OpeningRangeBreakoutSettings settings, decimal cashUsd, decimal usdPerEur)
    {
        settings.Validate();
        ArgumentOutOfRangeException.ThrowIfNegative(cashUsd);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usdPerEur);
        _settings = settings;
        _available = cashUsd;
        _fx = usdPerEur;
    }

    public decimal AvailableCashUsd
    {
        get
        {
            lock (_gate)
            {
                return _available;
            }
        }
    }

    public decimal UnsettledUsd
    {
        get
        {
            lock (_gate)
            {
                return _unsettled;
            }
        }
    }

    public decimal OpenRiskEur
    {
        get
        {
            lock (_gate)
            {
                return _riskUsd / _fx;
            }
        }
    }

    // Only the first call can authorize a fill.
    public Reservation Reserve(string id, SizingInput input)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (input.UsdPerEur != _fx) throw new ArgumentException("Taux de change incohérent.");
        var request = input with { AvailableSettledCashUsd = 0, CommittedRiskEur = 0 };
        lock (_gate)
        {
            if (_decisions.TryGetValue(id, out var previous))
            {
                if (previous.Input != request) throw new InvalidOperationException("Identifiant déjà utilisé.");
                return new Reservation(false, "DuplicateDecision", new SizingResult(0, 0, 0, 0, 0));
            }

            var size = PositionSizer.Calculate(_settings, input with
            {
                AvailableSettledCashUsd = _available, CommittedRiskEur = _riskUsd / _fx
            });
            var cost = size.NotionalUsd + size.CostsUsd;
            var reason = size.Shares == 0 ? Refusal(input, size.StopUsd)
                : size.NotionalUsd > _settings.PositionCapUsd ? "PositionLimit"
                : cost > _available ? "InsufficientCash"
                : size.RiskUsd > _settings.RiskPerTradeEur * _fx ? "TradeRiskLimit"
                : _riskUsd + size.RiskUsd > _settings.MaxOpenRiskEur * _fx ? "OpenRiskLimit"
                : "";
            var result = reason.Length == 0
                ? new Reservation(true, reason, size)
                : new Reservation(false, reason, new SizingResult(0, 0, 0, 0, 0));
            _decisions.Add(id, new Decision(request, result));
            if (result.Approved)
            {
                _available -= cost;
                _riskUsd += size.RiskUsd;
            }

            return result;
        }
    }

    private string Refusal(SizingInput input, decimal stop)
    {
        var fees = input.FixedRoundTripUsd + input.EntryUsd * input.RoundTripBps / 10_000m;
        if (input.EntryUsd > _settings.PositionCapUsd) return "PositionLimit";
        if (input.EntryUsd + fees > _available) return "InsufficientCash";
        var exit = ExecutionPrice.Sell(stop, input.TickSizeUsd, input.ExitSlippageBps);
        return input.EntryUsd - exit + fees > _settings.RiskPerTradeEur * _fx
            ? "TradeRiskLimit"
            : "OpenRiskLimit";
    }

    public void Cancel(string id)
    {
        Finish(id, null);
    }

    public void Close(string id, decimal exitUsd)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exitUsd);
        Finish(id, exitUsd);
    }

    private void Finish(string id, decimal? exit)
    {
        lock (_gate)
        {
            if (!_decisions.TryGetValue(id, out var d) || !d.Result.Approved)
                throw new InvalidOperationException("Aucune réservation approuvée.");
            if (d.Cancelled || d.Exit.HasValue)
            {
                if (d.Exit == exit) return;
                throw new InvalidOperationException("Réservation déjà terminée.");
            }

            var size = d.Result.Size;
            if (exit.HasValue) _unsettled += size.Shares * exit.Value;
            else _available += size.NotionalUsd + size.CostsUsd;
            _riskUsd -= size.RiskUsd;
            _decisions[id] = d with { Exit = exit, Cancelled = !exit.HasValue };
        }
    }

    private sealed record Decision(
        SizingInput Input,
        Reservation Result,
        decimal? Exit = null,
        bool Cancelled = false);
}