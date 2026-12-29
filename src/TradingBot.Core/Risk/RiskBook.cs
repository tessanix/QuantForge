namespace TradingBot.Core;

public sealed record Reservation(bool Approved, string Reason, SizingResult Size);

// One session, fixed FX. Fees for both legs are charged on entry.
// Close simulates a full fill on both legs. Cancel means no fill.
// Receipts stay unavailable until the next session's settled balance is supplied.
public sealed class RiskBook
{
    private readonly Dictionary<string, Decision> decisions = new(StringComparer.Ordinal);
    private readonly decimal fx;
    private readonly Lock gate = new();
    private readonly OpeningRangeBreakoutSettings settings;
    private decimal available, unsettled, riskUsd;

    public RiskBook(OpeningRangeBreakoutSettings settings, decimal cashUsd, decimal usdPerEur)
    {
        settings.Validate();
        ArgumentOutOfRangeException.ThrowIfNegative(cashUsd);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usdPerEur);
        this.settings = settings;
        available = cashUsd;
        fx = usdPerEur;
    }

    public decimal AvailableCashUsd
    {
        get
        {
            lock (gate)
            {
                return available;
            }
        }
    }

    public decimal UnsettledUsd
    {
        get
        {
            lock (gate)
            {
                return unsettled;
            }
        }
    }

    public decimal OpenRiskEur
    {
        get
        {
            lock (gate)
            {
                return riskUsd / fx;
            }
        }
    }

    // Only the first call can authorize a fill.
    public Reservation Reserve(string id, SizingInput input)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (input.UsdPerEur != fx) throw new ArgumentException("Taux de change incohérent.");
        var request = input with { AvailableSettledCashUsd = 0, CommittedRiskEur = 0 };
        lock (gate)
        {
            if (decisions.TryGetValue(id, out var previous))
            {
                if (previous.Input != request) throw new InvalidOperationException("Identifiant déjà utilisé.");
                return new Reservation(false, "DuplicateDecision", new SizingResult(0, 0, 0, 0, 0));
            }

            var size = PositionSizer.Calculate(settings, input with
            {
                AvailableSettledCashUsd = available, CommittedRiskEur = riskUsd / fx
            });
            var cost = size.NotionalUsd + size.CostsUsd;
            var reason = size.Shares == 0 ? Refusal(input, size.StopUsd)
                : size.NotionalUsd > settings.PositionCapUsd ? "PositionLimit"
                : cost > available ? "InsufficientCash"
                : size.RiskUsd > settings.RiskPerTradeEur * fx ? "TradeRiskLimit"
                : riskUsd + size.RiskUsd > settings.MaxOpenRiskEur * fx ? "OpenRiskLimit"
                : "";
            var result = reason.Length == 0
                ? new Reservation(true, reason, size)
                : new Reservation(false, reason, new SizingResult(0, 0, 0, 0, 0));
            decisions.Add(id, new Decision(request, result));
            if (result.Approved)
            {
                available -= cost;
                riskUsd += size.RiskUsd;
            }

            return result;
        }
    }

    private string Refusal(SizingInput input, decimal stop)
    {
        var fees = input.FixedRoundTripUsd + input.EntryUsd * input.RoundTripBps / 10_000m;
        if (input.EntryUsd > settings.PositionCapUsd) return "PositionLimit";
        if (input.EntryUsd + fees > available) return "InsufficientCash";
        return input.EntryUsd - stop + fees > settings.RiskPerTradeEur * fx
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
        lock (gate)
        {
            if (!decisions.TryGetValue(id, out var d) || !d.Result.Approved)
                throw new InvalidOperationException("Aucune réservation approuvée.");
            if (d.Cancelled || d.Exit.HasValue)
            {
                if (d.Exit == exit) return;
                throw new InvalidOperationException("Réservation déjà terminée.");
            }

            var size = d.Result.Size;
            if (exit.HasValue) unsettled += size.Shares * exit.Value;
            else available += size.NotionalUsd + size.CostsUsd;
            riskUsd -= size.RiskUsd;
            decisions[id] = d with { Exit = exit, Cancelled = !exit.HasValue };
        }
    }

    private sealed record Decision(SizingInput Input, Reservation Result, decimal? Exit = null, bool Cancelled = false);
}