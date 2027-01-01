namespace QuantForge.Infrastructure.MarketData;

/// <summary>
/// Variante diagnostique distincte : les horloges d'événement égales ne prouvent aucun ordre au marché.
/// Le garde, la provenance et l'absence d'engagement restent à contrôler par l'appelant.
/// </summary>
public static class EsEqualEventInterruption
{
    public static EsResolvedInterruptionProof Verify(
        EsReplaySession session,
        DateTimeOffset minuteStartUtc,
        DateTimeOffset availableAtUtc,
        IReadOnlyList<EsInterruptionStatus> statuses
    ) => EsInterruptionTimeline.Verify(session, minuteStartUtc, availableAtUtc, statuses,
        allowEqualEvents: true);

    internal static bool HasValidPriorEvent(
        IReadOnlyList<EsInterruptionStatus> statuses,
        EsInterruptionStatus prior,
        string sessionOpen,
        string minuteStart,
        string firstMinuteEnd
    ) {
        var available = statuses.Where(status => status.EventUtc == prior.EventUtc &&
            string.CompareOrdinal(status.ReceivedUtc, minuteStart) <= 0).ToArray();
        if (available.Length == 1) return true;
        if (prior.EventUtc != sessionOpen || available.Length < 2 ||
            available[0].Action != "6" || available[0].Reason != "1" || available[0].IsTrading != "Y" ||
            string.CompareOrdinal(available[0].ReceivedUtc, sessionOpen) < 0 ||
            string.CompareOrdinal(available[1].ReceivedUtc, firstMinuteEnd) >= 0)
            return false;
        return available.Skip(1).All(status => status.Action == "7" && status.Reason == "1" && status.IsTrading == "Y");
    }
}
