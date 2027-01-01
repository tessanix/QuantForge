using System.Text.Json;

namespace QuantForge.Tests;

internal static class SyntheticDefinition
{
    public static string Write(
        string directory,
        string strategy,
        string mode,
        string config,
        object inputs,
        string protocol = "docs/protocoles/orb/historique-synthetique.md"
    ) {
        var path = Path.Combine(directory, $"experiment-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            version = "qf.definition.v1", stage = "Synthetic", strategy, mode, protocol, config, inputs
        }));
        return path;
    }
}
