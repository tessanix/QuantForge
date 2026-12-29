namespace QuantForge.Core.Market;

// Session dates in New York. ValidUntil is exclusive, null means open-ended.
public sealed record InstrumentPeriod(
    string ListingId,
    Instrument Instrument,
    DateOnly ValidFrom,
    DateOnly? ValidUntil = null);

public sealed class InstrumentHistory
{
    private readonly Dictionary<string, InstrumentPeriod[]> byId;
    private readonly Dictionary<(string Exchange, string Symbol), InstrumentPeriod[]> byTicker;

    public InstrumentHistory(IEnumerable<InstrumentPeriod> periods)
    {
        ArgumentNullException.ThrowIfNull(periods);
        var rows = periods.ToArray();
        foreach (var row in rows)
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentNullException.ThrowIfNull(row.Instrument);
            ArgumentException.ThrowIfNullOrWhiteSpace(row.ListingId);
            if (row.ValidUntil <= row.ValidFrom || row.ListingId != row.ListingId.Trim())
                throw new ArgumentException("Période ou identifiant invalide.", nameof(periods));
        }

        byId = Index(rows, p => p.ListingId);
        byTicker = Index(rows, p => (p.Instrument.Exchange, p.Instrument.Symbol));
    }

    public Instrument? Resolve(string listingId, DateOnly date)
    {
        return Find(byId.GetValueOrDefault(listingId), date)?.Instrument;
    }

    public string? ResolveId(string exchange, string symbol, DateOnly date)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exchange);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var key = (exchange.Trim().ToUpperInvariant(), symbol.Trim().ToUpperInvariant());
        return Find(byTicker.GetValueOrDefault(key), date)?.ListingId;
    }

    private static InstrumentPeriod? Find(InstrumentPeriod[]? periods, DateOnly date)
    {
        return periods?.FirstOrDefault(p => p.ValidFrom <= date && (p.ValidUntil is null || date < p.ValidUntil));
    }

    private static Dictionary<TKey, InstrumentPeriod[]> Index<TKey>(
        InstrumentPeriod[] rows, Func<InstrumentPeriod, TKey> key) where TKey : notnull
    {
        var index = new Dictionary<TKey, InstrumentPeriod[]>();
        foreach (var group in rows.GroupBy(key))
        {
            var ordered = group.OrderBy(p => p.ValidFrom).ToArray();
            for (var i = 1; i < ordered.Length; i++)
                if (ordered[i - 1].ValidUntil is not { } end || end > ordered[i].ValidFrom)
                    throw new ArgumentException($"Périodes de cotation en conflit pour {group.Key}.");
            index.Add(group.Key, ordered);
        }

        return index;
    }
}