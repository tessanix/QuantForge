using System.Text.Json.Serialization;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record SyntheticOpeningData(
    string Symbol,
    decimal TickUsd,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume,
    decimal MeanOpeningVolume,
    decimal MeanDailyVolume,
    decimal AtrUsd,
    int DelaySeconds);

public sealed record SyntheticPriceEvent(int SecondsFromOpen, string Symbol, decimal PriceUsd)
{
    internal decimal? EntryPriority { get; init; }
    public decimal? LowUsd { get; init; }
    public decimal SlippageBps { get; init; }
}

public sealed record SyntheticDay(
    DateOnly Date,
    TimeOnly CloseNewYork,
    int RangeMinutes,
    int HistorySessions,
    decimal CashUsd,
    decimal UsdPerEur,
    decimal FixedRoundTripUsd,
    decimal RoundTripBps,
    SyntheticOpeningData[] Openings,
    SyntheticPriceEvent[] Quotes
) {
    internal string StopFill { get; init; } = "MinuteLow";
    internal string ExitMode { get; init; } = "Close";
    internal bool Intraday { get; init; }
    internal bool RawObservations { get; init; }
    internal decimal PendingSettlementUsd { get; init; }
    internal bool AllowEntries { get; init; } = true;
}

public sealed record RiskSnapshot(decimal EquityUsd, decimal PeakUsd, decimal DrawdownFraction);

public sealed record SessionEvent(
    DateTimeOffset AtUtc,
    string Symbol,
    string Kind,
    decimal? PriceUsd = null,
    int Shares = 0,
    string? Detail = null
) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? OpeningRelativeVolume { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RiskSnapshot? Risk { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Reasons { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OpeningIndicators? Indicators { get; init; }
}

public sealed record ClosedTrade(
    string Symbol,
    int Shares,
    decimal EntryUsd,
    decimal ExitUsd,
    decimal StopUsd,
    decimal FeesUsd,
    decimal NetUsd,
    string Reason,
    decimal MfeUsd = 0,
    decimal MaeUsd = 0,
    double DurationMinutes = 0);

public sealed record SessionReport(
    DateOnly Date,
    decimal InitialUsd,
    decimal AvailableCashUsd,
    decimal UnsettledUsd,
    decimal NetUsd,
    decimal OpenRiskEur,
    List<ClosedTrade> Trades,
    List<SessionEvent> Events);

internal readonly record struct SessionOutcome(
    decimal AvailableCashUsd,
    decimal UnsettledUsd,
    decimal NetUsd,
    SessionReport? Report);

public static class EquitySessionReplay
{
    public static SessionReport Run(
        OpeningRangeBreakoutSettings settings,
        SyntheticDay day,
        LossLimitMonitor? guard = null,
        IOpeningStrategy? strategy = null,
        IExitPolicy? exits = null
    ) {
        return Replay(settings, day, guard, strategy, exits, null).Report!;
    }

    internal static SessionOutcome Replay(
        OpeningRangeBreakoutSettings settings,
        SyntheticDay day,
        LossLimitMonitor? guard,
        IOpeningStrategy? strategy,
        IExitPolicy? exits,
        EquityReduction? reduction
    ) {
        settings.Validate();
        if (day.RangeMinutes != settings.OpeningMinutes || day.HistorySessions != settings.LookbackSessions ||
            day.CashUsd < 0 || day.UsdPerEur <= 0 || day.FixedRoundTripUsd < 0 || day.RoundTripBps < 0 ||
            day.Openings is not { Length: > 0 } || day.Quotes is null)
            throw new ArgumentException("Scénario incompatible avec les paramètres ORB.");
        if (day.ExitMode == "NearStopTarget1R" &&
            (day.StopFill != "MinuteLow" || day.Quotes.Any(q => q is null || q.LowUsd is null)))
            throw new ArgumentException("Cette variante exige un plus bas pour chaque minute et le stop MinuteLow.");
        if (day.ExitMode == "NearStopTarget1R")
        {
            var minutes = (int)(day.CloseNewYork - new TimeOnly(9, 30)).TotalMinutes;
            var expected = Enumerable.Range(day.RangeMinutes + 1, minutes - day.RangeMinutes - 1)
                .Select(m => m * 60).ToArray();
            if (day.Quotes.Length != expected.Length * day.Openings.Length || day.Openings.Any(opening =>
                !day.Quotes.Where(q => q.Symbol == opening.Symbol).Select(q => q.SecondsFromOpen).SequenceEqual(expected)))
                throw new ArgumentException("Cette variante exige toutes les minutes pour chaque symbole.");
        }
        var clock = new SessionClock(day.Date, day.CloseNewYork);
        var decision = clock.OpenUtc.AddMinutes(day.RangeMinutes);
        var expiry = decision.AddMinutes(55);
        var flatten = clock.CloseUtc.AddMinutes(-5);
        if (decision >= expiry || expiry >= flatten)
            throw new ArgumentException("Fenêtre incompatible avec les 55 minutes de surveillance.");
        var broker = new SimulatedEquityBroker(settings, day, clock, guard, exits ?? new ProtectiveExit(), expiry, flatten, reduction);
        clock.AdvanceTo(decision);
        var samples = day.Intraday
            ? day.Openings.ToDictionary(s => s.Symbol)
            : SelectEntries(settings, day, clock, strategy ?? new OpeningRangeBreakoutStrategy(), broker);
        broker.Observe();

        foreach (var quote in broker.Replay())
        {
            ArgumentNullException.ThrowIfNull(quote);
            var time = clock.OpenUtc.AddSeconds(quote.SecondsFromOpen);
            if (time < clock.NowUtc || time >= clock.CloseUtc ||
                !samples.TryGetValue(quote.Symbol, out var sample) || quote.PriceUsd <= 0 ||
                (!day.RawObservations && quote.PriceUsd % sample.TickUsd != 0))
                throw new ArgumentException("Transaction synthétique invalide ou hors séquence.");
            if (!day.Intraday && time >= expiry) broker.Expire();
            clock.AdvanceTo(time);
            broker.Process(quote, sample);
        }

        return broker.Finish();
    }

    private static Dictionary<string, SyntheticOpeningData> SelectEntries(
        OpeningRangeBreakoutSettings settings,
        SyntheticDay day,
        SessionClock clock,
        IOpeningStrategy strategy,
        SimulatedEquityBroker broker
    ) {
        var decision = clock.NowUtc;
        var samples = new Dictionary<string, SyntheticOpeningData>(StringComparer.Ordinal);
        var signals = new List<EntrySignal>();
        foreach (var sample in day.Openings)
        {
            ArgumentNullException.ThrowIfNull(sample);
            var instrument = new Instrument(sample.Symbol, "XNAS", "USD", sample.TickUsd);
            if (sample.Symbol != instrument.Symbol || !samples.TryAdd(sample.Symbol, sample) ||
                (!day.RawObservations && sample.High % sample.TickUsd != 0) || sample.DelaySeconds < 0)
                throw new ArgumentException("Symbole, échelon ou délai incorrect.");
            var candle = new Candle(instrument, clock.OpenUtc, decision, decision.AddSeconds(sample.DelaySeconds),
                sample.Open, sample.High, sample.Low, sample.Close, sample.Volume);
            var history = new OpeningStatistics(sample.MeanOpeningVolume, sample.MeanDailyVolume, sample.AtrUsd);
            var outcome = strategy.EvaluateDecision(settings, candle, history, decision);
            if (outcome.Signal != null)
                signals.Add(outcome.Signal);
            else if (broker.RecordsEvents)
                broker.Record(new SessionEvent(decision, sample.Symbol,
                    candle.IsAvailableAt(decision) ? "Filtered" : "Late")
                {
                    Reasons = outcome.Reasons,
                    Indicators = outcome.Indicators
                });
        }

        foreach (var signal in signals.OrderByDescending(s => s.RelativeVolume)
                     .ThenBy(s => s.Symbol, StringComparer.Ordinal))
        {
            if (day.AllowEntries) broker.Arm(signal);
            else if (broker.RecordsEvents) broker.Record(new SessionEvent(decision, signal.Symbol, "EntryScheduleBlocked"));
        }
        return samples;
    }
}
