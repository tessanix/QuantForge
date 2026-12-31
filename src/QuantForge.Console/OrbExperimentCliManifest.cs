using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Infrastructure;

/// <summary>Inventorie les fichiers explicitement consommés par les expériences ORB prises en charge.</summary>
internal static class OrbExperimentCliManifest
{
    public static bool Supports(string command) => command is
        "simulate" or "backtest" or "replay-march-2023" or "replay-2023" or "study-2023" or "compare-2023";

    /// <summary>Paramètres métier non sensibles qui ne sont pas présents dans un fichier d'entrée.</summary>
    public static IReadOnlyDictionary<string, string> GetParameters(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length == 0 || !Supports(args[0])) throw new ArgumentException("Expérience ORB non prise en charge.");
        if (args[0] != "replay-march-2023") return new Dictionary<string, string>(StringComparer.Ordinal);
        var symbol = args[3].ToUpperInvariant();
        if (symbol.Length == 0 || !symbol.All(char.IsAsciiLetter)) throw new ArgumentException("Symbole invalide.");
        return new Dictionary<string, string>(StringComparer.Ordinal) { ["symbol"] = symbol };
    }

    public static ExperimentManifestSession Start(
        string[] args,
        JsonSerializerOptions options,
        string protocolPath,
        ExperimentSourceSnapshot? sourceIdentity = null
    ) {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(protocolPath);
        if (args.Length == 0 || !Supports(args[0])) throw new ArgumentException("Expérience ORB non prise en charge.");
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["config"] = args[1],
            ["protocol"] = protocolPath,
            ["consoleAssembly"] = typeof(OrbExperimentCliManifest).Assembly.Location,
            ["coreAssembly"] = typeof(Instrument).Assembly.Location,
            ["backtestingAssembly"] = typeof(HistoricalReplay).Assembly.Location,
            ["infrastructureAssembly"] = typeof(ExperimentFileManifest).Assembly.Location
        };
        switch (args[0])
        {
            case "simulate":
                files["scenario"] = args[2];
                break;
            case "backtest":
                files["options"] = args[2];
                files["data"] = args[3];
                break;
            case "replay-march-2023":
                files["options"] = args[2];
                files["data"] = args[4];
                break;
            case "replay-2023" or "study-2023" or "compare-2023":
                files["options"] = args[2];
                files["universe"] = args[3];
                if (args[0] == "compare-2023") files["plans"] = args[5];
                break;
        }

        // Le fichier d'univers est identifié avant son interprétation et contrôlé à nouveau après l'inventaire.
        var initial = ExperimentFileManifest.Capture(files);
        if (args[0] is "replay-2023" or "study-2023" or "compare-2023")
        {
            var universe = JsonSerializer.Deserialize<HistoricalUniverse>(File.ReadAllText(args[3]), options)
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
                var file = Path.Combine(args[4], name);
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
