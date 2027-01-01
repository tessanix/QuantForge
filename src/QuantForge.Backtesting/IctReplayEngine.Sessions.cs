using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed partial class IctReplayEngine
{
    /// <summary>Rejeu détaillé sur calendrier hypothétique. La lecture des minutes reste différée.</summary>
    public static (IctReplayResult Result, TrialStop? Stop) RunSessions(
        Instrument instrument,
        IctReplaySettings settings,
        IEnumerable<Candle> minutes,
        IReadOnlyList<IctContextSession> sessions,
        string expiryId
    ) {
        ArgumentNullException.ThrowIfNull(minutes);
        ArgumentException.ThrowIfNullOrWhiteSpace(expiryId);
        ValidateSessions(sessions);
        var engine = new IctReplayEngine(instrument, settings);
        var stop = engine.ReplaySessions(minutes, sessions, expiryId, default);
        return (engine.Report(engine._finished), stop);
    }

    internal static void ValidateSessions(IReadOnlyList<IctContextSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        if (sessions.Count == 0 || sessions.Any(s => s is null || s.Breaks is null || s.Breaks.Any(b => b is null)))
            throw new ArgumentException("Séances ICT absentes ou incomplètes.", nameof(sessions));
    }

    internal static bool IsReplayError(Exception error) => error is InvalidOperationException or ArgumentException or
        InvalidDataException or IOException or FormatException or OverflowException or UnauthorizedAccessException or JsonException;

    internal TrialStop? ReplaySessions(
        IEnumerable<Candle> minutes,
        IReadOnlyList<IctContextSession> sessions,
        string expiryId,
        CancellationToken cancellationToken
    ) {
        DateTimeOffset? lastEnd = null, attemptedOpen = null;
        var stage = "Frames";
        try
        {
            // Chaque énumération construit son propre agrégateur de contexte et ses fenêtres M5.
            foreach (var frame in IctSessionFrames.Prepare(minutes, sessions, IctCalendarBasis.Hypothetical,
                         expiryId, _settings.AllowMissingMinutes))
            {
                cancellationToken.ThrowIfCancellationRequested();
                attemptedOpen = frame.Bar.OpenTimeUtc;
                stage = "Replay";
                Observe(frame);
                lastEnd = frame.Bar.CloseTimeUtc;
                attemptedOpen = null;
                stage = "Frames";
            }
            stage = "Finish";
            Complete(sessions[^1].CloseUtc);
            return null;
        }
        catch (Exception error) when (IsReplayError(error))
        {
            return new(stage, error.Message, attemptedOpen ?? NextExpected(sessions, lastEnd), true, lastEnd, Remaining);
        }
    }

    private static DateTimeOffset NextExpected(IReadOnlyList<IctContextSession> sessions, DateTimeOffset? lastEnd)
    {
        if (lastEnd is null) return sessions[0].OpenUtc;
        foreach (var session in sessions)
        {
            if (lastEnd.Value < session.OpenUtc) return session.OpenUtc;
            if (lastEnd.Value < session.CloseUtc) break;
        }
        return lastEnd.Value;
    }
}
