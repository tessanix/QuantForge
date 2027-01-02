using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

public enum IctBias
{
    Neutral,
    Bullish,
    Bearish
}

/// <summary>
/// Biais ICT exploratoire avec facteur de mèche fixé à 1,7, non attribué ici à un essai vérifié.
/// Il est calculé sur une journée terminée et reçue. Le calendrier appelant
/// garantit que les bougies fournies sont celles des séances précédentes consécutives.
/// Les prix sont exprimés dans la devise de l'instrument.
/// </summary>
public static class IctDailyBias
{
    private const decimal WickFactor = 1.7m;

    /// <summary>
    /// Null signifie que les données nécessaires ne sont pas encore disponibles ;
    /// Neutral est un biais déterminé mais sans direction. La bougie antérieure n'est
    /// nécessaire que si le corps est non nul et ses deux mèches dépassent le seuil.
    /// </summary>
    public static IctBias? Evaluate(Candle previousDay, Candle? earlierDay, DateTimeOffset decisionTime)
    {
        ArgumentNullException.ThrowIfNull(previousDay);
        if (!previousDay.IsAvailableAt(decisionTime)) return null;

        var body = Math.Abs(previousDay.Close - previousDay.Open);
        var upperWick = previousDay.High - Math.Max(previousDay.Open, previousDay.Close);
        var lowerWick = Math.Min(previousDay.Open, previousDay.Close) - previousDay.Low;

        if (upperWick * WickFactor < lowerWick && body * WickFactor < lowerWick)
            return IctBias.Bullish;
        if (lowerWick * WickFactor < upperWick && body * WickFactor < upperWick)
            return IctBias.Bearish;
        if (body == 0) return IctBias.Neutral;

        if (upperWick > WickFactor * body && lowerWick > WickFactor * body)
        {
            if (earlierDay is null || !earlierDay.IsAvailableAt(decisionTime)) return null;
            if (earlierDay.Instrument != previousDay.Instrument || earlierDay.CloseTimeUtc > previousDay.OpenTimeUtc)
                throw new ArgumentException("La journée antérieure doit précéder la journée analysée et concerner le même instrument.", nameof(earlierDay));
            return Direction(earlierDay.Open, earlierDay.Close);
        }

        return Direction(previousDay.Open, previousDay.Close);
    }

    private static IctBias Direction(decimal open, decimal close) => close > open
        ? IctBias.Bullish
        : close < open ? IctBias.Bearish : IctBias.Neutral;
}
