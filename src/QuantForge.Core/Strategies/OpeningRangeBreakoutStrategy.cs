using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Core;

public sealed record OpeningStatistics(decimal MeanOpeningVolume, decimal MeanDailyVolume, decimal AtrUsd);

public sealed record OpeningIndicators(
    decimal OpenUsd,
    decimal CloseUsd,
    long OpeningVolume,
    decimal MeanOpeningVolume,
    decimal MeanDailyVolume,
    decimal AtrUsd,
    decimal? RelativeVolume,
    decimal MinimumRelativeVolume,
    bool BullishOpening);

public sealed record EntrySignal(string Symbol, decimal TriggerUsd, decimal RelativeVolume)
{
    public OpeningIndicators? Indicators { get; init; }
}

public sealed record OpeningDecision(EntrySignal? Signal, IReadOnlyList<string> Reasons, OpeningIndicators? Indicators);

public interface IOpeningStrategy
{
    EntrySignal? Evaluate(
        OpeningRangeBreakoutSettings settings,
        Candle candle,
        OpeningStatistics history,
        DateTimeOffset now);

    OpeningDecision EvaluateDecision(
        OpeningRangeBreakoutSettings settings,
        Candle candle,
        OpeningStatistics history,
        DateTimeOffset now
    ) {
        var signal = Evaluate(settings, candle, history, now);
        return new OpeningDecision(signal, signal is null ? ["StrategyRejected"] : [], signal?.Indicators);
    }
}

public sealed class OpeningRangeBreakoutStrategy : IOpeningStrategy
{
    public EntrySignal? Evaluate(
        OpeningRangeBreakoutSettings settings,
        Candle candle,
        OpeningStatistics history,
        DateTimeOffset now
    ) {
        return EvaluateDecision(settings, candle, history, now).Signal;
    }

    public OpeningDecision EvaluateDecision(
        OpeningRangeBreakoutSettings settings,
        Candle candle,
        OpeningStatistics history,
        DateTimeOffset now
    ) {
        if (!candle.IsAvailableAt(now))
            return new OpeningDecision(null, ["OpeningUnavailable"], null);

        decimal? ratio = history.MeanOpeningVolume > 0 ? candle.Volume / history.MeanOpeningVolume : null;
        var indicators = new OpeningIndicators(candle.Open, candle.Close, candle.Volume, history.MeanOpeningVolume,
            history.MeanDailyVolume, history.AtrUsd, ratio, settings.MinimumRelativeVolume, candle.Close > candle.Open);

        var reasons = new List<string>();
        if (candle.Open <= 5m) reasons.Add("OpeningPriceTooLow");
        if (!indicators.BullishOpening) reasons.Add("NonBullishOpening");
        if (history.AtrUsd <= 0.50m) reasons.Add("InsufficientAtr");
        if (history.MeanDailyVolume < 1_000_000) reasons.Add("InsufficientDailyVolume");
        if (ratio is null) reasons.Add("InvalidMeanOpeningVolume");
        else if (ratio < settings.MinimumRelativeVolume) reasons.Add("InsufficientRelativeVolume");

        if (reasons.Count > 0 || ratio is null)
            return new OpeningDecision(null, reasons, indicators);

        var signal = new EntrySignal(candle.Instrument.Symbol, candle.High + settings.TriggerTicks * candle.Instrument.TickSize, ratio.Value)
        {
            Indicators = indicators
        };
        return new OpeningDecision(signal, reasons, indicators);
    }
}
