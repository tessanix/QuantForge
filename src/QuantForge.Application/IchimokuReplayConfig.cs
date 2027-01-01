using QuantForge.Backtesting;

namespace QuantForge.Application;

internal sealed record IchimokuReplayConfig(
    decimal InitialUsd,
    decimal RiskBudgetUsd,
    decimal EsMarginUsd,
    decimal MesMarginUsd,
    decimal EsRoundTripFeeUsd,
    decimal MesRoundTripFeeUsd,
    int ExitSlippageTicks,
    string StrategyZoneId,
    bool StressAmbiguity = false,
    IchimokuRiskLimits? RiskLimits = null
) {
    public IchimokuReplayOptions ToOptions() => new(InitialUsd, RiskBudgetUsd, EsMarginUsd,
        MesMarginUsd, EsRoundTripFeeUsd, MesRoundTripFeeUsd, ExitSlippageTicks,
        TimeZoneInfo.FindSystemTimeZoneById(StrategyZoneId), StressAmbiguity, RiskLimits);
}
