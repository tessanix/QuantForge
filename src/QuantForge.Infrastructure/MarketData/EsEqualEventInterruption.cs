using System.Globalization;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>
/// Variante diagnostique distincte : les horloges d'événement égales ne prouvent aucun ordre au marché.
/// Le garde, la provenance et l'absence d'engagement restent à contrôler par l'appelant.
/// </summary>
public static class EsEqualEventInterruption
{
    private static readonly Regex _timestamp = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{9}Z$", RegexOptions.CultureInvariant);

    public static EsResolvedInterruptionProof Verify(
        EsReplaySession session,
        DateTimeOffset minuteStartUtc,
        DateTimeOffset availableAtUtc,
        IReadOnlyList<EsInterruptionStatus> statuses
    ) {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(statuses);
        if (!IsUtcMinute(minuteStartUtc) || !IsUtcMinute(session.OpenUtc) || !IsUtcMinute(session.CloseUtc) ||
            availableAtUtc.Offset != TimeSpan.Zero || availableAtUtc != minuteStartUtc.AddMinutes(1) ||
            minuteStartUtc <= session.OpenUtc || minuteStartUtc.AddMinutes(1) >= session.CloseUtc ||
            minuteStartUtc == session.LiquidationBarStartUtc ||
            (session.MissingBarMinutes ?? []).Contains(minuteStartUtc) ||
            (session.MissingBarMinutes ?? []).Contains(minuteStartUtc.AddMinutes(-1)) ||
            (session.Breaks ?? []).Any(pause => minuteStartUtc <= pause.EndUtc && minuteStartUtc.AddMinutes(1) >= pause.StartUtc))
            throw new InvalidDataException("Minute de frontière, de liquidation, de lacune ou de pause non admissible.");

        var start = Boundary(minuteStartUtc);
        var end = Boundary(minuteStartUtc.AddMinutes(1));
        var sessionOpen = Boundary(session.OpenUtc);
        EsInterruptionStatus? prior = null;
        string? previousReceived = null;
        string? latestPriorEvent = null;
        var relevant = new List<EsInterruptionStatus>();
        foreach (var status in statuses)
        {
            if (status is null || !IsTimestamp(status.EventUtc) || !IsTimestamp(status.ReceivedUtc) ||
                string.CompareOrdinal(status.EventUtc, status.ReceivedUtc) > 0 ||
                (previousReceived is not null && string.CompareOrdinal(previousReceived, status.ReceivedUtc) >= 0))
                throw new InvalidDataException("Statuts temporellement invalides ou non ordonnés.");
            previousReceived = status.ReceivedUtc;
            if (string.CompareOrdinal(status.ReceivedUtc, start) <= 0)
            {
                if (latestPriorEvent is null || string.CompareOrdinal(status.EventUtc, latestPriorEvent) > 0)
                    latestPriorEvent = status.EventUtc;
                prior = status;
            }
            else if (string.CompareOrdinal(status.EventUtc, end) < 0 &&
                (string.CompareOrdinal(status.EventUtc, start) >= 0 || string.CompareOrdinal(status.ReceivedUtc, end) < 0))
                relevant.Add(status);
        }

        if (prior is null || prior.Action != "7" || prior.IsTrading != "Y" ||
            string.CompareOrdinal(prior.EventUtc, sessionOpen) < 0 ||
            string.CompareOrdinal(prior.ReceivedUtc, sessionOpen) < 0 ||
            string.CompareOrdinal(prior.EventUtc, start) > 0 || prior.EventUtc != latestPriorEvent ||
            !HasValidPriorEvent(statuses, prior, sessionOpen, start, Boundary(session.OpenUtc.AddMinutes(1))))
            throw new InvalidDataException("Statut Trading préalable à la minute non établi.");
        if (relevant.Count is not (2 or 3))
            throw new InvalidDataException("Une interruption et une reprise uniques sont requises.");
        var halt = relevant[0];
        var resume = relevant[^1];
        if (halt.Action != "1" || halt.Reason != "3" || halt.IsTrading != "N" ||
            resume.Action != "7" || resume.IsTrading != "Y" ||
            (relevant.Count == 3 && (relevant[1].Action != "6" || relevant[1].IsTrading != "Y")))
            throw new InvalidDataException("Transition d'interruption ou de reprise non prise en charge.");

        var equalPair = relevant.Count == 3 && relevant[1].EventUtc == resume.EventUtc;
        if (equalPair)
        {
            var indication = relevant[1];
            if (string.CompareOrdinal(halt.EventUtc, start) <= 0 ||
                string.CompareOrdinal(indication.EventUtc, halt.EventUtc) <= 0 ||
                string.CompareOrdinal(indication.ReceivedUtc, halt.ReceivedUtc) <= 0 ||
                string.CompareOrdinal(resume.ReceivedUtc, indication.ReceivedUtc) <= 0 ||
                string.CompareOrdinal(resume.ReceivedUtc, end) >= 0)
                throw new InvalidDataException("Ordre de reprise ou bornes intraminute non établis.");
        }
        else
        {
            var precedingReceived = start;
            foreach (var status in relevant)
            {
                if (string.CompareOrdinal(status.EventUtc, precedingReceived) <= 0 ||
                    string.CompareOrdinal(status.ReceivedUtc, end) >= 0)
                    throw new InvalidDataException("Ordre causal ou bornes intraminute non établis.");
                precedingReceived = status.ReceivedUtc;
            }
        }
        return new(minuteStartUtc, availableAtUtc, prior, relevant.ToArray());
    }

    private static bool HasValidPriorEvent(
        IReadOnlyList<EsInterruptionStatus> statuses,
        EsInterruptionStatus prior,
        string sessionOpen,
        string minuteStart,
        string firstMinuteEnd
    ) {
        var sameEvent = statuses.Where(status => status.EventUtc == prior.EventUtc).ToArray();
        var available = sameEvent.Where(status => string.CompareOrdinal(status.ReceivedUtc, minuteStart) <= 0).ToArray();
        if (available.Length == 1) return true;
        if (prior.EventUtc != sessionOpen || available.Length < 2 ||
            available[0].Action != "6" || available[0].Reason != "1" || available[0].IsTrading != "Y" ||
            string.CompareOrdinal(available[0].ReceivedUtc, sessionOpen) < 0 ||
            string.CompareOrdinal(available[1].ReceivedUtc, firstMinuteEnd) >= 0)
            return false;
        return available.Skip(1).All(status => status.Action == "7" && status.Reason == "1" && status.IsTrading == "Y");
    }

    private static bool IsUtcMinute(DateTimeOffset value) =>
        value.Offset == TimeSpan.Zero && value.Ticks % TimeSpan.TicksPerMinute == 0;

    private static bool IsTimestamp(string value) => value is not null && _timestamp.IsMatch(value) &&
        DateTimeOffset.TryParseExact(value[..19] + "Z", "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);

    private static string Boundary(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss'.000000000Z'", CultureInfo.InvariantCulture);
}
