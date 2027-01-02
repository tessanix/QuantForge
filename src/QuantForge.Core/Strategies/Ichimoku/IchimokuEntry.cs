namespace QuantForge.Core.Strategies;

/// <summary>
/// Minute ES et indicateurs en points. MinuteStart porte l'heure locale du fichier.
/// AvailableAt est la dernière réception parmi toutes les données utilisées.
/// PastSpanA et PastSpanB désignent le nuage observé 26 minutes auparavant.
/// </summary>
public sealed record IchimokuSnapshot(
    DateTimeOffset MinuteStart,
    DateTimeOffset AvailableAt,
    decimal Open,
    decimal Close,
    decimal Atr,
    decimal Tenkan,
    decimal PreviousTenkan,
    decimal Kijun,
    decimal SpanA,
    decimal SpanB,
    decimal SpanB5,
    decimal SpanB15,
    decimal PastSpanA,
    decimal PastSpanB,
    IReadOnlyList<decimal> Pivots
);

/// <summary>Niveaux théoriques en points, sans frais, glissement ni garantie d'exécution.</summary>
public sealed record IchimokuSignal(
    bool IsLong,
    decimal Entry,
    decimal Stop,
    decimal Target,
    int OffsetTicks
);

/// <summary>ES 53 sans pondération, ni inversion horaire, ni filtre de clustering.</summary>
public static class IchimokuEntry
{
    public const decimal TickSize = 0.25m;

    public static IchimokuSignal? Evaluate(IchimokuSnapshot snapshot, DateTimeOffset decisionUtc)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var start = snapshot.MinuteStart;
        if (decisionUtc < start.AddMinutes(1) || decisionUtc < snapshot.AvailableAt)
            return null;

        if (start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            start.Hour is not (7 or 12 or 16 or 17 or 18) || snapshot.Atr <= 0.3m)
            return null;

        var close = snapshot.Close;
        if (close >= Math.Min(snapshot.PastSpanA, snapshot.PastSpanB) &&
            close <= Math.Max(snapshot.PastSpanA, snapshot.PastSpanB))
            return null;

        var isLong = close > snapshot.Open;
        var direction = isLong ? 1 : -1;
        if (direction * (close - snapshot.SpanA) <= 0 ||
            direction * (close - snapshot.SpanB) <= 0 ||
            direction * (close - snapshot.SpanB5) <= 0 ||
            direction * (close - snapshot.SpanB15) <= 0 ||
            direction * (snapshot.Tenkan - snapshot.PreviousTenkan) < 0 ||
            !Crosses(snapshot.Open, close, snapshot.Kijun) ||
            !Crosses(snapshot.Open, close, snapshot.Tenkan))
            return null;

        var (stopTicks, targetTicks, offsetTicks) = snapshot.Atr switch
        {
            < 0.8m => (40, 30, 1),
            < 2m => (50, 40, 2),
            < 2.3m => (70, 40, 8),
            < 6m => (80, 80, 6),
            _ => (60, 80, 0)
        };

        // À faible ATR, le pivot reste obligatoire mais peut précéder la cible.
        var nearestDistance = snapshot.Pivots
            .Select(pivot => direction * (pivot - close))
            .Where(distance => distance >= 0)
            .Min(distance => (decimal?)distance);
        if (nearestDistance is null || snapshot.Atr > 4m && nearestDistance <= targetTicks * TickSize)
            return null;

        var tick = direction * TickSize;
        return new IchimokuSignal(
            isLong,
            close - offsetTicks * tick,
            close - stopTicks * tick,
            close + targetTicks * tick,
            offsetTicks
        );
    }

    private static bool Crosses(decimal open, decimal close, decimal level) =>
        close > open ? open <= level && level < close : open >= level && level > close;
}
