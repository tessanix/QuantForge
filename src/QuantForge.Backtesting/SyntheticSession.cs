using QuantForge.Core.Market;

using QuantForge.Core;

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

public sealed record SyntheticPriceEvent(int SecondsFromOpen, string Symbol, decimal PriceUsd);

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
    SyntheticPriceEvent[] Quotes);

public sealed record SessionEvent(
    DateTimeOffset AtUtc,
    string Symbol,
    string Kind,
    decimal? PriceUsd = null,
    int Shares = 0,
    string? Detail = null);

public sealed record ClosedTrade(
    string Symbol,
    int Shares,
    decimal EntryUsd,
    decimal ExitUsd,
    decimal StopUsd,
    decimal FeesUsd,
    decimal NetUsd,
    string Reason,
    decimal MfeUsd = 0, decimal MaeUsd = 0, double DurationMinutes = 0);

public sealed record SessionReport(
    DateOnly Date,
    decimal InitialUsd,
    decimal AvailableCashUsd,
    decimal UnsettledUsd,
    decimal NetUsd,
    decimal OpenRiskEur,
    List<ClosedTrade> Trades,
    List<SessionEvent> Events);

public static class SyntheticSession
{
    public static SessionReport Run(OpeningRangeBreakoutSettings settings, SyntheticDay day, LossLimitMonitor? guard = null,
        IOpeningStrategy? strategy = null, IExitPolicy? exits = null)
    {
        settings.Validate();
        if (day.RangeMinutes != settings.OpeningMinutes || day.HistorySessions != settings.LookbackSessions ||
            day.CashUsd < 0 || day.UsdPerEur <= 0 || day.FixedRoundTripUsd < 0 || day.RoundTripBps < 0 ||
            day.Openings is not { Length: > 0 } || day.Quotes is null)
            throw new ArgumentException("Scénario incompatible avec les paramètres ORB.");
        var clock = new SessionClock(day.Date, day.CloseNewYork);
        var decision = clock.OpenUtc.AddMinutes(day.RangeMinutes);
        var expiry = decision.AddMinutes(55);
        var flatten = clock.CloseUtc.AddMinutes(-5);
        if (decision >= expiry || expiry >= flatten)
            throw new ArgumentException("Fenêtre incompatible avec les 55 minutes de surveillance.");
        var broker = new SimulatedBroker(settings, day, clock, guard, exits ?? new ProtectiveExit(), expiry, flatten);
        clock.AdvanceTo(decision);
        var samples = SelectEntries(settings, day, clock, strategy ?? new OpeningRangeBreakoutStrategy(), broker);
        broker.Observe();

        foreach (var quote in broker.Replay())
        {
            ArgumentNullException.ThrowIfNull(quote);
            var time = clock.OpenUtc.AddSeconds(quote.SecondsFromOpen);
            if (time < clock.NowUtc || time >= clock.CloseUtc ||
                !samples.TryGetValue(quote.Symbol, out var sample) || quote.PriceUsd <= 0 ||
                quote.PriceUsd % sample.TickUsd != 0)
                throw new ArgumentException("Transaction synthétique invalide ou hors séquence.");
            if (time >= expiry) broker.Expire();
            clock.AdvanceTo(time);
            broker.Process(quote, sample);
        }

        return broker.Finish();
    }

    private static Dictionary<string, SyntheticOpeningData> SelectEntries(OpeningRangeBreakoutSettings settings, SyntheticDay day,
        SessionClock clock, IOpeningStrategy strategy, SimulatedBroker broker)
    {
        var decision = clock.NowUtc;
        var samples = new Dictionary<string, SyntheticOpeningData>(StringComparer.Ordinal);
        var signals = new List<EntrySignal>();
        foreach (var sample in day.Openings)
        {
            ArgumentNullException.ThrowIfNull(sample);
            var instrument = new Instrument(sample.Symbol, "XNAS", "USD", sample.TickUsd);
            if (sample.Symbol != instrument.Symbol || !samples.TryAdd(sample.Symbol, sample) ||
                sample.High % sample.TickUsd != 0 || sample.DelaySeconds < 0)
                throw new ArgumentException("Symbole, échelon ou délai incorrect.");
            var candle = new Candle(instrument, clock.OpenUtc, decision, decision.AddSeconds(sample.DelaySeconds),
                sample.Open, sample.High, sample.Low, sample.Close, sample.Volume);
            var signal = strategy.Evaluate(settings, candle,
                new OpeningStatistics(sample.MeanOpeningVolume, sample.MeanDailyVolume, sample.AtrUsd), clock.NowUtc);
            if (signal != null) signals.Add(signal);
            else
                broker.Record(new SessionEvent(decision, sample.Symbol,
                    candle.IsAvailableAt(decision) ? "Filtered" : "Late"));
        }

        foreach (var signal in signals.OrderByDescending(s => s.RelativeVolume)
                     .ThenBy(s => s.Symbol, StringComparer.Ordinal))
            broker.Arm(signal);
        return samples;
    }
}
