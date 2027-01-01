using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace QuantForge.Infrastructure.MarketData;

/// <summary>Statut reçu avant une minute sans bougie ; l'hypothèse de complétude n'est pas prouvée.</summary>
public sealed record EsMissingBarEvidenceRecord(
    DateTimeOffset MinuteUtc,
    string ContractId,
    string LastStatusReceivedUtc,
    string LastStatusEventUtc,
    string LastStatusAction,
    string LastStatusTrading,
    string StatusSha256,
    string InstrumentId,
    string Source,
    string Assumption,
    string StatusCoverageAssumption
);

/// <summary>Couverture de statut déclarée par l'appelant, qui ne prouve ni complétude ni authenticité.</summary>
public sealed record EsStatusEvidenceSegment(
    string ContractId,
    string InstrumentId,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    string StatusSha256
);

/// <summary>Manifeste externe des fichiers de statut et de leur couverture supposée.</summary>
public sealed record EsStatusEvidenceManifest(
    string Source,
    string StatusCoverageAssumption,
    IReadOnlyList<EsStatusEvidenceSegment> Segments
);

/// <summary>Contrôle le flux de statuts, sans affirmer que le flux de transactions est complet.</summary>
public static class EsMissingBarEvidence
{
    public const string RequiredAssumption = "AssumedCompleteSourceNoTrades";
    public const string RequiredCoverageAssumption = "AssumedCompleteStatusFeed";
    public const string SourceName = "Databento GLBX.MDP3";
    private const string Header = "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol";
    private static readonly Regex _timestamp = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{9}Z$", RegexOptions.CultureInvariant);
    private static readonly Regex _contract = new(@"^[A-Za-z0-9]{1,32}$", RegexOptions.CultureInvariant);
    private static readonly Regex _sha256 = new(@"^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Vérifie pour chaque minute l'état reçu avant son début et l'absence de message reçu pendant celle-ci.
    /// L'appelant déclare la complétude hypothétique du flux de transactions, qui n'est pas vérifiée ici.
    /// </summary>
    public static IReadOnlyDictionary<DateTimeOffset, EsMissingBarEvidenceRecord> Validate(
        IReadOnlyDictionary<DateTimeOffset, string> expectedContracts,
        string statusDirectory,
        string completenessAssumption,
        EsStatusEvidenceManifest manifest
    ) {
        ArgumentNullException.ThrowIfNull(expectedContracts);
        ArgumentException.ThrowIfNullOrWhiteSpace(statusDirectory);
        ArgumentNullException.ThrowIfNull(manifest);
        if (completenessAssumption != RequiredAssumption)
            throw new ArgumentException("Hypothèse explicite de complétude requise.", nameof(completenessAssumption));
        if (manifest.Source != SourceName || manifest.StatusCoverageAssumption != RequiredCoverageAssumption ||
            manifest.Segments is null)
            throw new ArgumentException("Source ou hypothèse de couverture de statut invalide.", nameof(manifest));

        foreach (var segment in manifest.Segments)
        {
            if (segment is null || segment.ContractId is null || !_contract.IsMatch(segment.ContractId) ||
                segment.InstrumentId is null ||
                !uint.TryParse(segment.InstrumentId, NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                segment.StartUtc.Offset != TimeSpan.Zero || segment.EndUtc.Offset != TimeSpan.Zero ||
                segment.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                segment.EndUtc.Ticks % TimeSpan.TicksPerMinute != 0 || segment.EndUtc <= segment.StartUtc ||
                segment.StatusSha256 is null || !_sha256.IsMatch(segment.StatusSha256))
                throw new ArgumentException("Segment de statut invalide.", nameof(manifest));
        }
        foreach (var segments in manifest.Segments.GroupBy(segment => segment.ContractId, StringComparer.Ordinal))
        {
            DateTimeOffset? previousEnd = null;
            foreach (var segment in segments.OrderBy(segment => segment.StartUtc))
            {
                if (previousEnd.HasValue && segment.StartUtc < previousEnd.Value)
                    throw new ArgumentException("Segments de statut dupliqués ou chevauchants.", nameof(manifest));
                previousEnd = segment.EndUtc;
            }
        }

        foreach (var (minute, contract) in expectedContracts)
        {
            if (minute.Offset != TimeSpan.Zero || minute.Ticks % TimeSpan.TicksPerMinute != 0 ||
                contract is null || !_contract.IsMatch(contract))
                throw new ArgumentException("Minute UTC ou nom de contrat invalide.", nameof(expectedContracts));
        }

        var result = new Dictionary<DateTimeOffset, EsMissingBarEvidenceRecord>();
        foreach (var group in expectedContracts.GroupBy(item => item.Value, StringComparer.Ordinal))
        {
            var covering = new Dictionary<DateTimeOffset, EsStatusEvidenceSegment>();
            foreach (var (minute, _) in group)
            {
                var matches = manifest.Segments.Where(segment => segment.ContractId == group.Key &&
                    segment.StartUtc <= minute && minute.AddMinutes(1) <= segment.EndUtc).ToArray();
                if (matches.Length != 1)
                    throw new InvalidDataException($"Couverture de statut absente ou ambiguë pour {minute:O}.");
                covering.Add(minute, matches[0]);
            }
            var file = Path.Combine(statusDirectory, group.Key + ".csv");
            var bytes = File.ReadAllBytes(file);
            var sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var statuses = ReadStatuses(bytes, group.Key, out var instrumentId);

            foreach (var (minute, _) in group)
            {
                var segment = covering[minute];
                if (!string.Equals(segment.StatusSha256, sha256, StringComparison.OrdinalIgnoreCase) ||
                    segment.InstrumentId != instrumentId)
                    throw new InvalidDataException($"Empreinte ou identifiant de statut incompatible pour {group.Key}.");
                var start = TimestampBoundary(minute);
                var end = TimestampBoundary(minute.AddMinutes(1));
                (string Received, string Event, string Action, string Trading)? previous = null;
                foreach (var status in statuses)
                {
                    if (string.CompareOrdinal(status.Received, start) <= 0)
                    {
                        previous = status;
                        continue;
                    }
                    if (string.CompareOrdinal(status.Received, end) < 0)
                        throw new InvalidDataException($"Message de statut reçu pendant la minute {minute:O}.");
                    break;
                }
                if (previous is null || previous.Value.Trading != "Y" || previous.Value.Action != "7" ||
                    string.CompareOrdinal(previous.Value.Received, TimestampBoundary(segment.StartUtc)) < 0)
                    throw new InvalidDataException($"Statut ouvert non établi pour la minute {minute:O}.");

                result.Add(minute, new(minute, group.Key, previous.Value.Received, previous.Value.Event,
                    previous.Value.Action, previous.Value.Trading, sha256, instrumentId, SourceName,
                    RequiredAssumption, RequiredCoverageAssumption));
            }
        }
        return result;
    }

    internal static List<(string Received, string Event, string Action, string Trading)> ReadStatuses(
        byte[] bytes, string contract, out string instrument)
    {
        using var reader = new StringReader(Encoding.UTF8.GetString(bytes));
        if (reader.ReadLine()?.TrimStart('\uFEFF') != Header)
            throw new InvalidDataException($"En-tête de statut invalide pour {contract}.");

        var statuses = new List<(string Received, string Event, string Action, string Trading)>();
        string? instrumentId = null;
        string? previousReceived = null;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var fields = line.Split(',');
            if (fields.Length != 12 || fields[2] != "18" || fields[3] != "1" || fields[11] != contract ||
                !uint.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                !uint.TryParse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                !uint.TryParse(fields[6], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                !uint.TryParse(fields[7], NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                !IsStatus(fields[8]) || !IsStatus(fields[9]) || !IsStatus(fields[10]) ||
                !IsTimestamp(fields[0]) || !IsTimestamp(fields[1]) ||
                string.CompareOrdinal(fields[1], fields[0]) > 0 ||
                (previousReceived is not null && string.CompareOrdinal(fields[0], previousReceived) <= 0))
                throw new InvalidDataException($"Statut invalide ou hors ordre pour {contract}.");
            instrumentId ??= fields[4];
            if (instrumentId != fields[4])
                throw new InvalidDataException($"Identifiant d'instrument multiple pour {contract}.");
            previousReceived = fields[0];
            statuses.Add((fields[0], fields[1], fields[5], fields[8]));
        }
        if (instrumentId is null)
            throw new InvalidDataException($"Aucun statut pour {contract}.");

        instrument = instrumentId;
        return statuses;
    }

    private static bool IsStatus(string value) => value is "Y" or "N" or "~";

    private static bool IsTimestamp(string value) => _timestamp.IsMatch(value) &&
        DateTimeOffset.TryParseExact(value[..19] + "Z", "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);

    private static string TimestampBoundary(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss'.000000000Z'", CultureInfo.InvariantCulture);
}
