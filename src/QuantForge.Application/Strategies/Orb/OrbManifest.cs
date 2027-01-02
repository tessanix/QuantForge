using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure;

namespace QuantForge.Application;

/// <summary>Inventorie les fichiers explicitement consommés par les expériences ORB prises en charge.</summary>
internal static class OrbManifest
{
    public static ExperimentManifestSession Start(
        ExperimentRequest request,
        JsonSerializerOptions options,
        string protocolPath,
        ExperimentSourceSnapshot sourceIdentity
    ) {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(protocolPath);
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = request.Config,
            ["protocol"] = protocolPath,
            ["applicationAssembly"] = typeof(ExperimentRunner).Assembly.Location,
            [HostAssembly.Role] = HostAssembly.Path,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(EquityHistoricalReplay).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        foreach (var (name, value) in request.Inputs)
            if (name != "directory") files[name] = value;

        // Le fichier d'univers est identifié avant son interprétation et contrôlé à nouveau après l'inventaire.
        var initial = ExperimentFileManifest.Capture(files);
        if (request.Inputs.ContainsKey("universe"))
        {
            var universe = JsonSerializer.Deserialize<HistoricalUniverse>(File.ReadAllText(request["universe"]), options)
                ?? throw new InvalidDataException("Univers absent.");
            if (universe.FirstMonth < 1 || universe.LastMonth > 12 || universe.FirstMonth > universe.LastMonth ||
                universe.Symbols is not { Length: > 0 } ||
                universe.Symbols.Any(symbol => string.IsNullOrWhiteSpace(symbol) || !symbol.All(char.IsAsciiLetterUpper)) ||
                universe.Symbols.Distinct(StringComparer.Ordinal).Count() != universe.Symbols.Length)
                throw new InvalidDataException("Univers 2023 invalide.");
            foreach (var symbol in universe.Symbols)
            for (var month = universe.FirstMonth; month <= universe.LastMonth; month++)
            {
                var name = $"{symbol}-2023{month:00}.json";
                var file = Path.Combine(request["directory"], name);
                files[$"cache:{symbol}:{month:00}"] = file;
                files[$"cacheMeta:{symbol}:{month:00}"] = file + ".meta.json";
            }
        }
        ExperimentFileManifest.Verify(initial);
        var session = ExperimentManifestSession.Start(files, sourceIdentity);
        ExperimentFileManifest.Verify(initial);
        return session;
    }
}
