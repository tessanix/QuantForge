namespace QuantForge.Core.Market;

/// <summary>Bougie de séance sur [OpenTimeUtc, CloseTimeUtc[. Uniquement les bougies terminées.</summary>
public sealed record Candle
{
    public Candle(Instrument instrument, DateTimeOffset openTimeUtc, DateTimeOffset closeTimeUtc,
        DateTimeOffset availableAtUtc, decimal open, decimal high, decimal low, decimal close, long volume)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        if (closeTimeUtc <= openTimeUtc)
            throw new ArgumentException("Durée de bougie non positive.", nameof(closeTimeUtc));
        if (availableAtUtc < closeTimeUtc)
            throw new ArgumentException("Disponibilité antérieure à la clôture.", nameof(availableAtUtc));
        if (low <= 0m || low > Math.Min(open, close) || high < Math.Max(open, close))
            throw new ArgumentException("Prix OHLC incohérents.");
        ArgumentOutOfRangeException.ThrowIfNegative(volume);

        Instrument = instrument;
        OpenTimeUtc = openTimeUtc.ToUniversalTime();
        CloseTimeUtc = closeTimeUtc.ToUniversalTime();
        AvailableAtUtc = availableAtUtc.ToUniversalTime();
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
    }

    public Instrument Instrument { get; }
    public DateTimeOffset OpenTimeUtc { get; }
    public DateTimeOffset CloseTimeUtc { get; }
    public DateTimeOffset AvailableAtUtc { get; }
    public decimal Open { get; }
    public decimal High { get; }
    public decimal Low { get; }
    public decimal Close { get; }
    public long Volume { get; }

    public bool IsAvailableAt(DateTimeOffset decisionTime)
    {
        return AvailableAtUtc <= decisionTime;
    }
}