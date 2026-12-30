using QuantForge.Core.Strategies;

namespace QuantForge.Core;

public sealed record SizingInput(
    decimal EntryUsd,
    decimal DailyAtrUsd,
    decimal UsdPerEur,
    decimal AvailableSettledCashUsd,
    decimal CommittedRiskEur,
    decimal FixedRoundTripUsd,
    decimal RoundTripBps,
    decimal TickSizeUsd
) {
    public decimal ExitSlippageBps { get; init; }
}

public static class ExecutionPrice
{
    public static decimal Buy(decimal price, decimal tick, decimal bps) =>
        decimal.Ceiling(price * (1 + bps / 10_000m) / tick) * tick;

    public static decimal Sell(decimal price, decimal tick, decimal bps) =>
        decimal.Floor(price * (1 - bps / 10_000m) / tick) * tick;
}

public sealed record SizingResult(
    int Shares,
    decimal StopUsd,
    decimal NotionalUsd,
    decimal CostsUsd,
    decimal RiskUsd);

public static class PositionSizer
{
    // Both cash and risk must already reflect outstanding orders.
    public static SizingResult Calculate(OpeningRangeBreakoutSettings settings, SizingInput input)
    {
        settings.Validate();
        if (input.TickSizeUsd <= 0 || input.EntryUsd <= 0 || input.DailyAtrUsd <= 0 || input.UsdPerEur <= 0 ||
            input.AvailableSettledCashUsd < 0 || input.CommittedRiskEur < 0 ||
            input.FixedRoundTripUsd < 0 || input.RoundTripBps < 0 || input.ExitSlippageBps is < 0 or >= 10_000)
            throw new ArgumentException("Prix, volatilité, change ou budgets invalides.");

        var rawStop = input.EntryUsd - settings.StopAtrFraction * input.DailyAtrUsd;
        // Round the protective sell stop down before computing the risk per share.
        var stop = rawStop - rawStop % input.TickSizeUsd;
        var distance = input.EntryUsd - ExecutionPrice.Sell(stop, input.TickSizeUsd, input.ExitSlippageBps);
        if (distance <= 0 || distance >= input.EntryUsd)
            throw new ArgumentException("Distance du stop invalide.");

        var remainingEur = settings.MaxOpenRiskEur - input.CommittedRiskEur;
        var budgetUsd = Math.Min(remainingEur, settings.RiskPerTradeEur) * input.UsdPerEur;
        var variableCost = input.EntryUsd * input.RoundTripBps / 10_000m;
        var fixedCost = input.FixedRoundTripUsd;
        var maxCash = (input.AvailableSettledCashUsd - fixedCost) / (input.EntryUsd + variableCost);
        var maxRisk = (budgetUsd - fixedCost) / (distance + variableCost);
        var maxPosition = settings.PositionCapUsd / input.EntryUsd;
        var limit = Math.Min(maxPosition, Math.Min(maxCash, maxRisk));
        var shares = checked((int)Math.Max(0m, decimal.Floor(limit)));
        var costs = shares == 0 ? 0m : fixedCost + shares * variableCost;
        return new SizingResult(shares, stop, shares * input.EntryUsd,
            costs, shares * distance + costs);
    }
}