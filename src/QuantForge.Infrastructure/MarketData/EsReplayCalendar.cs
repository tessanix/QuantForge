using QuantForge.Core.Market;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Une pause de négociation [StartUtc, EndUtc[ comprise dans une séance.</summary>
public sealed record EsReplayBreak(DateTimeOffset StartUtc, DateTimeOffset EndUtc);

/// <summary>Une séance [OpenUtc, CloseUtc[ avec pauses éventuelles fournies par l'appelant.</summary>
public sealed record EsReplaySession(DateTimeOffset OpenUtc, DateTimeOffset CloseUtc, DateTimeOffset LiquidationBarStartUtc)
{
    public IReadOnlyList<EsReplayBreak>? Breaks { get; init; }
    /// <summary>Disponibilité supposée ou vérifiée du calendrier de la séance, à justifier par l'appelant.</summary>
    public DateTimeOffset? ScheduleKnownAtUtc { get; init; }
    /// <summary>Minutes ouvertes sans bougie, sous l'hypothèse explicite et non prouvée d'absence de trades.</summary>
    public IReadOnlyList<DateTimeOffset>? MissingBarMinutes { get; init; }
}

public sealed record EsReplayBar(
    Candle Bar,
    Candle? PriorSession,
    DateTimeOffset LiquidationBarStartUtc,
    bool ScheduledBreak,
    bool MissingBarBefore = false,
    IReadOnlyList<DateTimeOffset>? MissingBarMinutesBefore = null
);

/// <summary>Contrôle strict de couverture. Les séances doivent être complètes, y compris la première.</summary>
public static class EsReplayCalendar
{
    public static IEnumerable<EsReplayBar> Prepare(
        IEnumerable<Candle> source,
        IReadOnlyList<EsReplaySession> sessions,
        bool allowMissingBarMinutes = false
    )
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sessions);
        if (sessions.Count < 2) throw new ArgumentException("Deux séances complètes au minimum sont requises.", nameof(sessions));
        DateTimeOffset? previousClose = null;
        foreach (var session in sessions)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (session.OpenUtc.Offset != TimeSpan.Zero || session.CloseUtc.Offset != TimeSpan.Zero ||
                session.LiquidationBarStartUtc.Offset != TimeSpan.Zero ||
                session.OpenUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                session.CloseUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                session.LiquidationBarStartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                session.CloseUtc <= session.OpenUtc || session.LiquidationBarStartUtc < session.OpenUtc ||
                session.LiquidationBarStartUtc >= session.CloseUtc ||
                (previousClose.HasValue && session.OpenUtc < previousClose.Value))
                throw new ArgumentException("Séance UTC invalide ou chevauchante.", nameof(sessions));
            var previousBreakEnd = session.OpenUtc;
            foreach (var scheduledBreak in session.Breaks ?? [])
            {
                if (scheduledBreak is null || scheduledBreak.StartUtc.Offset != TimeSpan.Zero ||
                    scheduledBreak.EndUtc.Offset != TimeSpan.Zero ||
                    scheduledBreak.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    scheduledBreak.EndUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    scheduledBreak.StartUtc <= session.OpenUtc || scheduledBreak.EndUtc >= session.CloseUtc ||
                    scheduledBreak.EndUtc <= scheduledBreak.StartUtc || scheduledBreak.StartUtc < previousBreakEnd ||
                    (session.LiquidationBarStartUtc >= scheduledBreak.StartUtc &&
                     session.LiquidationBarStartUtc < scheduledBreak.EndUtc))
                    throw new ArgumentException("Pause UTC invalide ou chevauchante, ou liquidation pendant une pause.", nameof(sessions));
                previousBreakEnd = scheduledBreak.EndUtc;
            }
            var missingMinutes = session.MissingBarMinutes ?? [];
            if (!allowMissingBarMinutes && missingMinutes.Count > 0)
                throw new ArgumentException("Les minutes sans bougie exigent une variante explicitement activée.", nameof(sessions));
            DateTimeOffset? previousMissing = null;
            foreach (var missing in missingMinutes)
            {
                if (missing.Offset != TimeSpan.Zero || missing.Ticks % TimeSpan.TicksPerMinute != 0 ||
                    missing <= session.OpenUtc || missing >= session.CloseUtc.AddMinutes(-1) ||
                    missing == session.LiquidationBarStartUtc ||
                    (previousMissing.HasValue && missing <= previousMissing.Value) ||
                    (session.Breaks ?? []).Any(pause => missing >= pause.StartUtc && missing < pause.EndUtc))
                    throw new ArgumentException("Minute sans bougie invalide, dupliquée ou incompatible avec la séance.", nameof(sessions));
                previousMissing = missing;
            }
            previousClose = session.CloseUtc;
        }

        using var rows = source.GetEnumerator();
        bool hasNext = rows.MoveNext();
        Candle? prior = null;
        previousClose = null;
        foreach (var session in sessions)
        {
            var bars = new List<Candle>();
            var breakBefore = new List<bool>();
            var missingBefore = new List<IReadOnlyList<DateTimeOffset>?>();
            var breaks = session.Breaks ?? [];
            var missingMinutes = session.MissingBarMinutes ?? [];
            var breakIndex = 0;
            var missingIndex = 0;
            var pendingBreak = previousClose.HasValue && session.OpenUtc > previousClose.Value;
            var pendingMissing = new List<DateTimeOffset>();
            for (var start = session.OpenUtc; start < session.CloseUtc; start = start.AddMinutes(1))
            {
                if (breakIndex < breaks.Count && start == breaks[breakIndex].StartUtc)
                {
                    start = breaks[breakIndex++].EndUtc.AddMinutes(-1);
                    pendingBreak = true;
                    continue;
                }
                if (missingIndex < missingMinutes.Count && start == missingMinutes[missingIndex])
                {
                    if (hasNext && rows.Current is { } actual && actual.OpenTimeUtc == start)
                        throw new InvalidDataException($"Bougie présente pour une minute déclarée manquante {start:O}.");
                    missingIndex++;
                    pendingMissing.Add(start);
                    continue;
                }
                if (!hasNext) throw new InvalidDataException($"Minute manquante {start:O}.");
                var bar = rows.Current ?? throw new InvalidDataException("Bougie absente.");
                if (bar.OpenTimeUtc != start || bar.CloseTimeUtc != start.AddMinutes(1) ||
                    bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m)
                    throw new InvalidDataException($"Minute inattendue ou manquante {start:O}.");
                if (bar.AvailableAtUtc != bar.CloseTimeUtc)
                    throw new InvalidDataException("La disponibilité doit coïncider avec la fin de minute.");
                bars.Add(bar);
                breakBefore.Add(pendingBreak);
                missingBefore.Add(pendingMissing.Count > 0 ? pendingMissing.ToArray() : null);
                pendingBreak = false;
                pendingMissing.Clear();
                hasNext = rows.MoveNext();
            }

            var instrument = bars[0].Instrument;
            if (bars.Any(bar => bar.Instrument != instrument) || (prior is not null && prior.Instrument != instrument))
                throw new InvalidDataException("Instrument incohérent.");
            for (var i = 0; i < bars.Count; i++)
                yield return new(bars[i], prior, session.LiquidationBarStartUtc,
                    breakBefore[i], missingBefore[i] is not null, missingBefore[i]);
            prior = new Candle(instrument, session.OpenUtc, session.CloseUtc, session.CloseUtc,
                bars[0].Open, bars.Max(bar => bar.High), bars.Min(bar => bar.Low), bars[^1].Close,
                checked(bars.Sum(bar => bar.Volume)));
            previousClose = session.CloseUtc;
        }
        if (hasNext) throw new InvalidDataException("Bougie hors calendrier.");
    }
}
