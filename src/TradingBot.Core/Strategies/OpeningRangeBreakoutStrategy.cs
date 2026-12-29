using TradingBot.Core.Market;

namespace TradingBot.Core;

public sealed record OpeningStatistics(decimal MeanOpeningVolume, decimal MeanDailyVolume, decimal AtrUsd);

public sealed record EntrySignal(string Symbol, decimal TriggerUsd, decimal RelativeVolume);

public interface IOpeningStrategy
{
    EntrySignal? Evaluate(OpeningRangeBreakoutSettings settings, Candle candle, OpeningStatistics history, DateTimeOffset now);
}

public sealed class OpeningRangeBreakoutStrategy : IOpeningStrategy
{
    public EntrySignal? Evaluate(OpeningRangeBreakoutSettings settings, Candle candle, OpeningStatistics history, DateTimeOffset now)
    {
        if (!candle.IsAvailableAt(now) || candle.Open <= 5 || candle.Close <= candle.Open ||
            history.AtrUsd <= 0.50m || history.MeanDailyVolume < 1_000_000 ||
            history.MeanOpeningVolume <= 0) return null;
        var ratio = candle.Volume / history.MeanOpeningVolume;
        return ratio < settings.MinimumRelativeVolume
            ? null
            : new EntrySignal(candle.Instrument.Symbol, candle.High + candle.Instrument.TickSize, ratio);
    }
}
