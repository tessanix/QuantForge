using TradingBot.Core;

namespace TradingBot.Backtesting;

public interface IExitPolicy
{
    string? Evaluate(decimal price, decimal stop, DateTimeOffset time, DateTimeOffset flatten);
}

public sealed class ProtectiveExit : IExitPolicy
{
    public string? Evaluate(decimal price, decimal stop, DateTimeOffset time, DateTimeOffset flatten) =>
        time >= flatten ? "Liquidation" : price <= stop ? "Stop" : null;
}

internal sealed class SimulatedPosition(decimal entryUsd, SizingResult size, DateTimeOffset opened)
{
    public decimal Entry { get; } = entryUsd;
    public SizingResult Size { get; } = size;
    public DateTimeOffset Opened { get; } = opened;
    public decimal Mark { get; private set; } = entryUsd;
    public decimal Mfe { get; private set; }
    public decimal Mae { get; private set; }

    public void Update(decimal price)
    {
        Mark = price;
        var excursion = (price - Entry) * Size.Shares;
        Mfe = Math.Max(Mfe, excursion);
        Mae = Math.Min(Mae, excursion);
    }

    public ClosedTrade Close(string symbol, string reason, DateTimeOffset time) =>
        new(symbol, Size.Shares, Entry, Mark, Size.StopUsd, Size.CostsUsd,
            (Mark - Entry) * Size.Shares - Size.CostsUsd, reason,
            Mfe, Mae, (time - Opened).TotalMinutes);
}
