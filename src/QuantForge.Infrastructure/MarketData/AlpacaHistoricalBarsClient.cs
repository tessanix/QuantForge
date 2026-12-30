using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace QuantForge.Infrastructure.MarketData;

// Read-only client. HttpClient authentication is configured by the caller.
// Historical OHLC timestamps are bar starts; availability at the time remains unknown.
public sealed record AlpacaBar(
    [property: JsonPropertyName("t"), JsonRequired] DateTimeOffset StartUtc,
    [property: JsonPropertyName("o"), JsonRequired] decimal Open,
    [property: JsonPropertyName("h"), JsonRequired] decimal High,
    [property: JsonPropertyName("l"), JsonRequired] decimal Low,
    [property: JsonPropertyName("c"), JsonRequired] decimal Close,
    [property: JsonPropertyName("v"), JsonRequired] long Volume);

public sealed record AlpacaBarsPage(
    [property: JsonPropertyName("bars")] Dictionary<string, AlpacaBar[]>? Bars,
    [property: JsonPropertyName("next_page_token")] string? NextPageToken);

public sealed class AlpacaHistoricalBarsClient(HttpClient client)
{
    public async Task<IReadOnlyList<AlpacaBar>> GetMinuteBarsAsync(
        string symbol,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (!symbol.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-')
            || endExclusiveUtc <= startUtc)
            throw new ArgumentException("Symbole ou intervalle invalide.");

        var normalized = symbol.ToUpperInvariant();
        var result = new List<AlpacaBar>();
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        string? token = null;
        do
        {
            var query = $"v2/stocks/bars?symbols={Uri.EscapeDataString(normalized)}" +
                $"&timeframe=1Min&feed=sip&adjustment=raw&asof=-&sort=asc&limit=10000" +
                $"&start={Uri.EscapeDataString(startUtc.ToUniversalTime().ToString("O"))}" +
                $"&end={Uri.EscapeDataString(endExclusiveUtc.ToUniversalTime().ToString("O"))}";
            if (token != null) query += $"&page_token={Uri.EscapeDataString(token)}";
            using var response = await client.GetAsync(query, cancellationToken);
            response.EnsureSuccessStatusCode();
            var page = await response.Content.ReadFromJsonAsync<AlpacaBarsPage>(cancellationToken)
                ?? throw new InvalidDataException("Réponse Alpaca vide.");
            if (page.Bars is null) throw new InvalidDataException("Champ bars manquant.");
            if (page.Bars.Keys.Any(k => k != normalized))
                throw new InvalidDataException("Symbole inattendu.");
            if (page.Bars.TryGetValue(normalized, out var bars))
                result.AddRange(bars.Where(b => b.StartUtc >= startUtc && b.StartUtc < endExclusiveUtc));
            if (result.Count > 2000000) throw new InvalidDataException("Trop de barres, réduire la période demandée.");
            token = page.NextPageToken;
            if (token is not null && (token.Length == 0 || !tokens.Add(token)))
                throw new InvalidDataException("Pagination Alpaca cyclique.");
        } while (token != null);

        return result;
    }
}