using System.Text.Json;
using System.Text.RegularExpressions;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

internal static class ExperimentCliManifest
{
    private static readonly Regex _contract = new("^[A-Za-z0-9]{1,32}$", RegexOptions.CultureInvariant);

    public static ExperimentManifestSession Start(
        string[] args,
        JsonSerializerOptions options,
        string? protocolPath = null,
        ExperimentSourceSnapshot? sourceIdentity = null
    ) {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = args[1], ["data"] = args[2],
            ["consoleAssembly"] = typeof(ExperimentCliManifest).Assembly.Location,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(IchimokuReplay).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        if (protocolPath is not null) files["protocol"] = protocolPath;
        var calendarMode = args[0] is not ("ichimoku-csv-observed" or "ichimoku-replay");
        var diagnostic = args[0] is "ichimoku-csv-v1-diagnostic" or "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
        var provenance = args[0] is "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events";
        if (calendarMode) files["sessions"] = args[3];
        if (calendarMode && args[0] != "ichimoku-csv-unknown") files["rolls"] = args[4];
        if (diagnostic) files["statusManifest"] = args[6];
        var initial = ExperimentFileManifest.Capture(files);
        if (diagnostic)
        {
            var sessions = JsonSerializer.Deserialize<EsReplaySession[]>(File.ReadAllText(args[3]), options) ?? throw new InvalidDataException("Séances absentes.");
            var status = JsonSerializer.Deserialize<EsStatusEvidenceManifest>(File.ReadAllText(args[6]), options) ?? throw new InvalidDataException("Statuts absents.");
            if (sessions.Any(session => session is null) || status.Segments is null) throw new InvalidDataException("Séances ou segments de statut absents.");
            var active = status.Segments.Where(segment => segment is not null && sessions.Any(session => session.OpenUtc >= segment.StartUtc && session.CloseUtc <= segment.EndUtc)).Select(segment => segment.ContractId).Distinct(StringComparer.Ordinal).ToArray();
            foreach (var contract in active)
            {
                if (contract is null || !_contract.IsMatch(contract)) throw new InvalidDataException("Contrat de statut invalide.");
                files[$"status:{contract}"] = Path.Combine(args[5], contract + ".csv");
            }
            if (provenance)
            {
                var rolls = JsonSerializer.Deserialize<FuturesContractSegment[]>(File.ReadAllText(args[4]), options) ?? throw new InvalidDataException("Échéances absentes.");
                if (rolls.Any(segment => segment is null)) throw new InvalidDataException("Échéance absente.");
                foreach (var contract in rolls.Where(segment => sessions.Any(session => session.OpenUtc >= segment.StartUtc && session.CloseUtc <= segment.EndUtc)).Select(segment => segment.ContractId).Distinct(StringComparer.Ordinal))
                {
                    if (contract is null || !_contract.IsMatch(contract)) throw new InvalidDataException("Contrat OHLCV invalide.");
                    var directory = Path.Combine(args[8], contract);
                    files[$"partitionManifest:{contract}"] = Path.Combine(directory, "manifest.json");
                    files[$"normalized:{contract}"] = Path.Combine(directory, "ohlcv-1m.csv");
                    files[$"raw:{contract}"] = Path.Combine(args[9], contract + ".csv");
                }
            }
        }
        ExperimentFileManifest.Verify(initial);
        var capture = ExperimentManifestSession.Start(files, sourceIdentity);
        ExperimentFileManifest.Verify(initial);
        return capture;
    }
}
