using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Preuve locale d'une interruption résolue, sans preuve de remplissage ni d'exhaustivité du flux.</summary>
public sealed record EsResolvedInterruptionEvidenceRecord(
    string ContractId,
    string InstrumentId,
    string StatusSha256,
    EsResolvedInterruptionProof Interruption
);

/// <summary>
/// Raccorde le garde des statuts au classificateur intraminute. Chaque incident doit être résolu ;
/// l'appelant doit encore vérifier les bougies et l'absence d'engagement au début de la minute.
/// </summary>
public static class EsResolvedInterruptionEvidence
{
    public static IReadOnlyList<EsResolvedInterruptionEvidenceRecord> Inspect(
        IReadOnlyList<EsReplaySession> sessions,
        string statusDirectory,
        EsStatusEvidenceManifest manifest
    ) => InspectCore(sessions, statusDirectory, manifest, allowEqualEvents: false);

    /// <summary>Variante distincte ; les égalités d'événement ne démontrent pas un ordre de marché.</summary>
    public static IReadOnlyList<EsResolvedInterruptionEvidenceRecord> InspectEqualEventVariant(
        IReadOnlyList<EsReplaySession> sessions,
        string statusDirectory,
        EsStatusEvidenceManifest manifest
    ) => InspectCore(sessions, statusDirectory, manifest, allowEqualEvents: true);

    private static IReadOnlyList<EsResolvedInterruptionEvidenceRecord> InspectCore(
        IReadOnlyList<EsReplaySession> sessions,
        string statusDirectory,
        EsStatusEvidenceManifest manifest,
        bool allowEqualEvents
    ) {
        var incidents = EsUnscheduledInterruptionGuard.Inspect(sessions, statusDirectory, manifest);
        var result = new List<EsResolvedInterruptionEvidenceRecord>();
        foreach (var group in incidents.GroupBy(item => item.ContractId, StringComparer.Ordinal))
        {
            // Le garde a déjà validé la structure, l'identité et l'ordre du même fichier.
            // La seconde lecture doit porter exactement sur les octets attestés par le manifeste.
            var bytes = File.ReadAllBytes(Path.Combine(statusDirectory, group.Key + ".csv"));
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (group.Any(item => !string.Equals(item.StatusSha256, hash, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Le fichier de statut a changé pendant le contrôle : {group.Key}.");
            using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
            _ = reader.ReadLine();
            var statuses = new List<EsInterruptionStatus>();
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                var fields = line.Split(',');
                statuses.Add(new(fields[1], fields[0], fields[5], fields[6], fields[8]));
            }
            foreach (var minuteGroup in group.GroupBy(item => (item.SessionOpenUtc, item.SessionCloseUtc, Minute: Minute(item.EventUtc))))
            {
                var minute = minuteGroup.Key.Minute;
                foreach (var item in minuteGroup)
                {
                    if (Minute(item.ReceivedUtc) != minute)
                        throw Refusal(item, "réception hors minute");
                    if (!(item.Action == "1" && item.Reason == "3" && item.IsTrading == "N") &&
                        !(item.Action is "6" or "7" && item.IsTrading == "Y"))
                        throw Refusal(item, "statut non pris en charge");
                }
                var halts = minuteGroup.Where(item => item.Action == "1" && item.Reason == "3" && item.IsTrading == "N").ToArray();
                if (halts.Length != 1)
                    throw Refusal(minuteGroup.First(), "interruption absente ou multiple");
                var incident = halts[0];
                var session = sessions.SingleOrDefault(item => item.OpenUtc == incident.SessionOpenUtc &&
                    item.CloseUtc == incident.SessionCloseUtc)
                    ?? throw new InvalidDataException("Séance de l'interruption absente ou ambiguë.");
                EsResolvedInterruptionProof proof;
                try
                {
                    proof = allowEqualEvents
                        ? EsEqualEventInterruption.Verify(session, minute, minute.AddMinutes(1), statuses)
                        : EsResolvedInterruption.Verify(session, minute, minute.AddMinutes(1), statuses);
                }
                catch (InvalidDataException error) { throw Refusal(incident, error.Message, error); }
                foreach (var item in minuteGroup)
                    if (!proof.Transitions.Any(transition => transition.EventUtc == item.EventUtc &&
                        transition.ReceivedUtc == item.ReceivedUtc && transition.Action == item.Action &&
                        transition.Reason == item.Reason && transition.IsTrading == item.IsTrading))
                        throw Refusal(item, "incident et preuve de statut incompatibles");
                result.Add(new(group.Key, incident.InstrumentId, hash, proof));
            }
        }
        return result.OrderBy(item => item.Interruption.MinuteStartUtc).ToArray();
    }

    private static InvalidDataException Refusal(EsUnscheduledInterruption incident, string reason, Exception? inner = null) =>
        new($"Interruption refusée : contrat {incident.ContractId}, minute {Minute(incident.EventUtc):O}, événement {incident.EventUtc}, réception {incident.ReceivedUtc}, motif {reason}.", inner);

    private static DateTimeOffset Minute(string timestamp)
    {
        var time = DateTimeOffset.ParseExact(timestamp[..19] + "Z", "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        return new DateTimeOffset(time.Year, time.Month, time.Day, time.Hour, time.Minute, 0, TimeSpan.Zero);
    }
}
