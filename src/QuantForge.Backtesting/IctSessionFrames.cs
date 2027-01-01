using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

/// <summary>Prépare un flux ICT strict à partir de minutes et de séances déclarées.</summary>
public static class IctSessionFrames
{
    private static readonly TimeZoneInfo _newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    /// <summary>
    /// Le calendrier est une hypothèse fournie, non une attestation. Les pauses internes
    /// ne sont pas raccordées. Seuls les trous internes hors liquidation sont optionnels.
    /// </summary>
    public static IEnumerable<IctReplayFrame> Prepare(
        IEnumerable<Candle> source,
        IReadOnlyList<IctContextSession> sessions,
        IctCalendarBasis basis,
        string expiryId,
        bool allowMissingMinutes = false
    ) {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentException.ThrowIfNullOrWhiteSpace(expiryId);
        var context = new IctContextAggregator(sessions, basis);
        using var rows = source.GetEnumerator();
        var hasNext = rows.MoveNext();
        var firstSession = true;
        foreach (var session in sessions)
        {
            if (session.Breaks.Count != 0)
                throw new InvalidDataException("Pauses intrajournalières ICT non raccordées.");
            var localLiquidation = session.TradingDate.ToDateTime(new TimeOnly(16, 45));
            if (_newYork.IsInvalidTime(localLiquidation) || _newYork.IsAmbiguousTime(localLiquidation))
                throw new InvalidDataException("Liquidation ICT ambiguë.");
            var liquidation = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localLiquidation, _newYork));
            if (liquidation < session.OpenUtc || liquidation >= session.CloseUtc)
                throw new InvalidDataException("Liquidation ICT hors séance.");
            IctEntryInputs? ContextAtClose(Candle m5)
            {
                if (allowMissingMinutes)
                    context.SkipIncompleteBefore(m5.OpenTimeUtc, m5.AvailableAtUtc);
                if (context.Observe(m5, m5.AvailableAtUtc) is not { } snapshot) return null;
                return new IctEntryInputs(snapshot.CurrentM5, snapshot.PartialH4, snapshot.PreviousDay,
                    snapshot.EarlierDay, snapshot.PreviousWeek, snapshot.SinceMidnight, 0m,
                    m5.AvailableAtUtc, new IctSwingTrendResult(IctTrend.Range, [], []),
                    m5.AvailableAtUtc, false, false);
            }
            for (var start = session.OpenUtc; start < session.CloseUtc; start = start.AddMinutes(1))
            {
                if (allowMissingMinutes && hasNext && rows.Current is { } next &&
                    next.OpenTimeUtc > start && next.OpenTimeUtc < session.CloseUtc &&
                    start != session.OpenUtc && start != liquidation)
                    continue;
                if (!hasNext || rows.Current is null || rows.Current.OpenTimeUtc != start)
                    throw new InvalidDataException($"Minute ICT manquante ou inattendue : {start:O}.");
                var bar = rows.Current;
                yield return new IctReplayFrame(bar, session.TradingDate, liquidation, null,
                    !firstSession && start == session.OpenUtc, expiryId) { ContextFactory = ContextAtClose };
                hasNext = rows.MoveNext();
            }
            firstSession = false;
        }
        if (hasNext) throw new InvalidDataException("Minute hors période ICT demandée.");
    }
}
