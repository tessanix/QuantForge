using System.Text.Json;
using System.Text.RegularExpressions;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

namespace QuantForge.Application;

internal static class IchimokuManifest
{
    private static readonly Regex _contract = new("^[A-Za-z0-9]{1,32}$", RegexOptions.CultureInvariant);

    public static ExperimentManifestSession Start(
        ExperimentRequest request,
        JsonSerializerOptions options,
        string protocolPath,
        ExperimentSourceSnapshot sourceIdentity
    ) {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = request.Config, ["data"] = request["data"],
            ["applicationAssembly"] = typeof(ExperimentRunner).Assembly.Location,
            [HostAssembly.Role] = HostAssembly.Path,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(IchimokuReplay).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        files["protocol"] = protocolPath;
        var calendarMode = request.Inputs.ContainsKey("sessions");
        var diagnostic = request.Inputs.ContainsKey("statusManifest");
        var provenance = request.Inputs.ContainsKey("normalizedDirectory");
        if (calendarMode)
        {
            files["sessions"] = request["sessions"];
            files["rolls"] = request["rolls"];
        }
        if (diagnostic) files["statusManifest"] = request["statusManifest"];
        var initial = ExperimentFileManifest.Capture(files);
        if (diagnostic)
        {
            var sessions = JsonSerializer.Deserialize<EsReplaySession[]>(File.ReadAllText(request["sessions"]), options) ?? throw new InvalidDataException("Séances absentes.");
            var status = JsonSerializer.Deserialize<EsStatusEvidenceManifest>(File.ReadAllText(request["statusManifest"]), options) ?? throw new InvalidDataException("Statuts absents.");
            if (sessions.Any(session => session is null) || status.Segments is null) throw new InvalidDataException("Séances ou segments de statut absents.");
            var active = status.Segments.Where(segment => segment is not null && sessions.Any(session => session.OpenUtc >= segment.StartUtc && session.CloseUtc <= segment.EndUtc)).Select(segment => segment.ContractId).Distinct(StringComparer.Ordinal).ToArray();
            foreach (var contract in active)
            {
                if (contract is null || !_contract.IsMatch(contract)) throw new InvalidDataException("Contrat de statut invalide.");
                files[$"status:{contract}"] = Path.Combine(request["statusDirectory"], contract + ".csv");
            }
            if (provenance)
            {
                var rolls = JsonSerializer.Deserialize<FuturesContractSegment[]>(File.ReadAllText(request["rolls"]), options) ?? throw new InvalidDataException("Échéances absentes.");
                if (rolls.Any(segment => segment is null)) throw new InvalidDataException("Échéance absente.");
                foreach (var contract in rolls.Where(segment => sessions.Any(session => session.OpenUtc >= segment.StartUtc && session.CloseUtc <= segment.EndUtc)).Select(segment => segment.ContractId).Distinct(StringComparer.Ordinal))
                {
                    if (contract is null || !_contract.IsMatch(contract)) throw new InvalidDataException("Contrat OHLCV invalide.");
                    var directory = Path.Combine(request["normalizedDirectory"], contract);
                    files[$"partitionManifest:{contract}"] = Path.Combine(directory, "manifest.json");
                    files[$"normalized:{contract}"] = Path.Combine(directory, "ohlcv-1m.csv");
                    files[$"raw:{contract}"] = Path.Combine(request["rawDirectory"], contract + ".csv");
                }
            }
        }
        ExperimentFileManifest.Verify(initial);
        var capture = ExperimentManifestSession.Start(files, sourceIdentity);
        ExperimentFileManifest.Verify(initial);
        return capture;
    }
}
