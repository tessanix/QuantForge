namespace QuantForge.Infrastructure.MarketData;

/// <summary>Variante diagnostique : liquidation UTC habituelle ou vingt minutes avant la clôture si elle est avancée.</summary>
public static class EsEarlyCloseLiquidation
{
    /// <summary>Applique la règle de la variante ; l'appelant doit justifier la source et la date de connaissance.</summary>
    public static EsReplaySession Apply(EsReplaySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.ScheduleKnownAtUtc is not { } knownAt ||
            session.LiquidationBarStartUtc.Offset != TimeSpan.Zero ||
            session.LiquidationBarStartUtc.TimeOfDay != new TimeSpan(20, 40, 0) ||
            session.LiquidationBarStartUtc.UtcDateTime.Date != session.CloseUtc.UtcDateTime.Date)
            throw new ArgumentException("Calendrier daté et liquidation habituelle à 20 h 40 UTC requis.", nameof(session));
        var liquidation = Select(session.OpenUtc, session.CloseUtc, session.LiquidationBarStartUtc,
            knownAt, session.Breaks ?? []);
        return session with { LiquidationBarStartUtc = liquidation };
    }

    public static DateTimeOffset Select(
        DateTimeOffset sessionOpenUtc,
        DateTimeOffset sessionCloseUtc,
        DateTimeOffset usualLiquidationUtc,
        DateTimeOffset scheduleKnownAtUtc,
        IReadOnlyList<EsReplayBreak> breaks
    ) {
        ArgumentNullException.ThrowIfNull(breaks);
        if (sessionOpenUtc.Offset != TimeSpan.Zero || sessionCloseUtc.Offset != TimeSpan.Zero ||
            usualLiquidationUtc.Offset != TimeSpan.Zero || scheduleKnownAtUtc.Offset != TimeSpan.Zero ||
            sessionOpenUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            sessionCloseUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            usualLiquidationUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            usualLiquidationUtc.TimeOfDay != new TimeSpan(20, 40, 0) ||
            usualLiquidationUtc.UtcDateTime.Date != sessionCloseUtc.UtcDateTime.Date ||
            sessionCloseUtc <= sessionOpenUtc || scheduleKnownAtUtc > sessionOpenUtc ||
            (usualLiquidationUtc.AddDays(-1) >= sessionOpenUtc && usualLiquidationUtc.AddDays(-1) < sessionCloseUtc))
            throw new ArgumentException("Séance UTC invalide ou calendrier non connu avant ouverture.");

        var previousBreakEnd = sessionOpenUtc;
        foreach (var scheduledBreak in breaks)
        {
            if (scheduledBreak is null || scheduledBreak.StartUtc.Offset != TimeSpan.Zero ||
                scheduledBreak.EndUtc.Offset != TimeSpan.Zero ||
                scheduledBreak.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                scheduledBreak.EndUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                scheduledBreak.StartUtc <= sessionOpenUtc || scheduledBreak.EndUtc >= sessionCloseUtc ||
                scheduledBreak.EndUtc <= scheduledBreak.StartUtc || scheduledBreak.StartUtc < previousBreakEnd)
                throw new ArgumentException("Pause UTC invalide ou chevauchante.", nameof(breaks));
            previousBreakEnd = scheduledBreak.EndUtc;
        }

        var beforeClose = sessionCloseUtc.AddMinutes(-20);
        var liquidation = usualLiquidationUtc < beforeClose ? usualLiquidationUtc : beforeClose;
        if (liquidation < sessionOpenUtc || liquidation >= sessionCloseUtc ||
            breaks.Any(item => liquidation >= item.StartUtc && liquidation < item.EndUtc))
            throw new ArgumentException("Liquidation proposée hors séance ou pendant une pause.");
        return liquidation;
    }
}
