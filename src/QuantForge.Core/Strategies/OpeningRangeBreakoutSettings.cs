namespace QuantForge.Core.Strategies;

public sealed record OpeningRangeBreakoutSettings(
    int OpeningMinutes,
    int LookbackSessions,
    decimal MinimumRelativeVolume,
    int MaxCandidates,
    decimal StopAtrFraction,
    decimal PositionCapUsd,
    decimal RiskPerTradeEur,
    decimal MaxOpenRiskEur
) {
    public int TriggerTicks { get; init; } = 1;

    public void Validate()
    {
        if (OpeningMinutes is not (5 or 15 or 30 or 60))
            throw new ArgumentException("Durée ORB attendue en minutes : 5, 15, 30 ou 60.");
        if (TriggerTicks <= 0 || LookbackSessions <= 0 || MinimumRelativeVolume <= 0 || MaxCandidates <= 0)
            throw new ArgumentException("Les paramètres de sélection doivent être positifs.");
        if (StopAtrFraction <= 0 || PositionCapUsd <= 0 || RiskPerTradeEur <= 0 ||
            MaxOpenRiskEur < RiskPerTradeEur)
            throw new ArgumentException("Limites de risque incohérentes.");
    }
}