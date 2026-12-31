namespace QuantForge.Core.Risk;

/// <summary>
/// Prix en points d'indice. Budgets, marges et frais en USD, déjà nets des réservations.
/// AvailableMarginUsd est le cash libre qui couvre marge et frais aller-retour réservés.
/// La marge et les frais sont des hypothèses par contrat, fournies par le scénario.
/// </summary>
public sealed record FuturesRiskInput(
    decimal EntryPrice,
    decimal StopPrice,
    bool IsLong,
    decimal AvailableMarginUsd,
    decimal AvailableRiskUsd,
    int ExitSlippageTicks,
    decimal EsMarginUsd,
    decimal MesMarginUsd,
    decimal EsRoundTripFeeUsd,
    decimal MesRoundTripFeeUsd
);

/// <summary>Risque théorique, sans garantie contre les gaps ou les exécutions partielles.</summary>
public sealed record FuturesSizingResult(
    string? Contract,
    int Quantity,
    decimal MarginUsd,
    decimal RoundTripFeesUsd,
    decimal RiskUsd,
    string? Refusal
);

public static class FuturesRisk
{
    private const decimal TickSize = 0.25m;

    public static FuturesSizingResult Size(FuturesRiskInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.EntryPrice <= 0m || input.StopPrice <= 0m ||
            input.EntryPrice % TickSize != 0m || input.StopPrice % TickSize != 0m ||
            (input.IsLong ? input.StopPrice >= input.EntryPrice : input.StopPrice <= input.EntryPrice) ||
            input.AvailableMarginUsd < 0m || input.AvailableRiskUsd < 0m ||
            input.ExitSlippageTicks < 0 || input.EsMarginUsd <= 0m || input.MesMarginUsd <= 0m ||
            input.EsRoundTripFeeUsd < 0m || input.MesRoundTripFeeUsd < 0m)
            throw new ArgumentException("Prix, budgets, marges ou coûts futures invalides.", nameof(input));

        var ticks = Math.Abs(input.EntryPrice - input.StopPrice) / TickSize + input.ExitSlippageTicks;
        var es = Candidate("ES", ticks, 12.5m, input.EsMarginUsd, input.EsRoundTripFeeUsd, input);
        var mes = Candidate("MES", ticks, 1.25m, input.MesMarginUsd, input.MesRoundTripFeeUsd, input);
        if (es.Quantity == 0 && mes.Quantity == 0)
        {
            var marginPossible = input.AvailableMarginUsd >= Math.Min(
                input.EsMarginUsd + input.EsRoundTripFeeUsd,
                input.MesMarginUsd + input.MesRoundTripFeeUsd);
            var riskPossible = input.AvailableRiskUsd >= Math.Min(
                ticks * 12.5m + input.EsRoundTripFeeUsd,
                ticks * 1.25m + input.MesRoundTripFeeUsd);
            var reason = !marginPossible ? "InsufficientMargin" :
                !riskPossible ? "InsufficientRiskBudget" : "NoContractFits";
            return new FuturesSizingResult(null, 0, 0m, 0m, 0m, reason);
        }

        return es.RiskUsd >= mes.RiskUsd ? es : mes;
    }

    private static FuturesSizingResult Candidate(
        string contract,
        decimal ticks,
        decimal tickValueUsd,
        decimal marginUsd,
        decimal roundTripFeeUsd,
        FuturesRiskInput input
    ) {
        var risk = ticks * tickValueUsd + roundTripFeeUsd;
        var quantity = (int)Math.Min(int.MaxValue, decimal.Floor(Math.Min(
            input.AvailableMarginUsd / (marginUsd + roundTripFeeUsd),
            input.AvailableRiskUsd / risk)));
        return new FuturesSizingResult(contract, quantity, quantity * marginUsd,
            quantity * roundTripFeeUsd, quantity * risk, null);
    }
}
