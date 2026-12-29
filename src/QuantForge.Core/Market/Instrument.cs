namespace QuantForge.Core.Market;

public sealed record Instrument
{
    public Instrument(string symbol, string exchange, string currency, decimal tickSize)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(exchange);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tickSize);

        Symbol = symbol.Trim().ToUpperInvariant();
        Exchange = exchange.Trim().ToUpperInvariant();
        Currency = currency.Trim().ToUpperInvariant();
        if (Currency.Length != 3 || !Currency.All(char.IsAsciiLetter))
            throw new ArgumentException("Code devise attendu sur trois lettres.", nameof(currency));
        TickSize = tickSize;
    }

    public string Symbol { get; }
    public string Exchange { get; }
    public string Currency { get; }
    public decimal TickSize { get; }
}