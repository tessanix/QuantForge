using System.Text.Json;

namespace QuantForge.Infrastructure.MarketData;

public static class AlpacaBarJson
{
    public static string Format(IReadOnlyList<AlpacaBar> bars)
    {
        if (bars.Count == 0) return "[]";

        // Flat records contain only numbers and an ISO timestamp.
        return JsonSerializer.Serialize(bars).Replace("},{", "},\n{", StringComparison.Ordinal);
    }
}
