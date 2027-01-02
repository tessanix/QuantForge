using QuantForge.Core;

namespace QuantForge.Backtesting;

public interface IExitPolicy
{
    string? Evaluate(
        decimal price,
        decimal stop,
        DateTimeOffset time,
        DateTimeOffset flatten
    );
}

public sealed class ProtectiveExit : IExitPolicy
{
    public string? Evaluate(
        decimal price,
        decimal stop,
        DateTimeOffset time,
        DateTimeOffset flatten
    ) {
        return time >= flatten ? "Liquidation" : price <= stop ? "Stop" : null;
    }
}

internal sealed class SimulatedEquityPosition(decimal entryUsd, SizingResult size, DateTimeOffset opened)
{
    public decimal Entry { get; } = entryUsd;
    public decimal ActiveStopUsd { get; private set; } = size.StopUsd;
    private decimal InitialDistanceUsd => Entry - Size.StopUsd;
    public SizingResult Size { get; } = size;
    public DateTimeOffset Opened { get; } = opened;
    public decimal Mark { get; private set; } = entryUsd;
    public decimal Mfe { get; private set; }
    public decimal Mae { get; private set; }
    private bool _nearStop;
    private bool _protectionRaised;

    public void ObserveCompletedLow(decimal low)
    {
        if (low < Entry - 0.75m * InitialDistanceUsd) _nearStop = true;
    }

    public bool RaiseNearStopProtection(decimal tick)
    {
        if (!_nearStop || _protectionRaised || Mark < Entry + 0.20m * InitialDistanceUsd) return false;
        _protectionRaised = true;
        var candidate = decimal.Floor((Entry + 0.20m * InitialDistanceUsd) / tick) * tick;
        if (candidate <= ActiveStopUsd) return false;
        ActiveStopUsd = candidate;
        return true;
    }

    public string? AdditionalExit(string mode, DateTimeOffset now) => mode switch
    {
        "Time60" when now >= Opened.AddMinutes(60) => "Time60",
        "Target2R" when Mark >= Entry + 2 * InitialDistanceUsd => "Target2R",
        "NearStopTarget1R" when Mark >= Entry + InitialDistanceUsd => "Target1R",
        _ => null
    };

    public bool RaiseStop(decimal tick)
    {
        var candidate = decimal.Floor((Mark - InitialDistanceUsd) / tick) * tick;
        if (candidate <= ActiveStopUsd) return false;
        ActiveStopUsd = candidate;
        return true;
    }

    public void Update(decimal price)
    {
        Mark = price;
        RecordExcursion(price);
    }

    public void RecordExcursion(decimal price)
    {
        var excursion = (price - Entry) * Size.Shares;
        Mfe = Math.Max(Mfe, excursion);
        Mae = Math.Min(Mae, excursion);
    }

    public ClosedTrade Close(string symbol, string reason, DateTimeOffset time)
    {
        return new ClosedTrade(symbol, Size.Shares, Entry, Mark, Size.StopUsd, Size.CostsUsd,
            (Mark - Entry) * Size.Shares - Size.CostsUsd, reason,
            Mfe, Mae, (time - Opened).TotalMinutes);
    }
}
