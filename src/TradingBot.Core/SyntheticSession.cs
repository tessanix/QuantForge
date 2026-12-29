using TradingBot.Core.Market;

namespace TradingBot.Core;

public sealed record OpeningSample(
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

public sealed record QuoteSample(int SecondsFromOpen, string Symbol, decimal PriceUsd);

public sealed record SyntheticDay(
    DateOnly Date,
    TimeOnly CloseNewYork,
    int RangeMinutes,
    int HistorySessions,
    decimal CashUsd,
    decimal UsdPerEur,
    decimal FixedRoundTripUsd,
    decimal RoundTripBps,
    OpeningSample[] Openings,
    QuoteSample[] Quotes);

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
    public static SessionReport Run(OrbSettings settings, SyntheticDay day, LossGuard? guard = null,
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
        var book = new RiskBook(settings, day.CashUsd, day.UsdPerEur);
        var events = new List<SessionEvent> { new(clock.OpenUtc, "", "Open") };
        var trades = new List<ClosedTrade>();
        var samples = new Dictionary<string, OpeningSample>(StringComparer.Ordinal);
        var signals = new List<EntrySignal>();
        strategy ??= new OrbStrategy();
        exits ??= new ProtectiveExit();
        clock.AdvanceTo(decision);
        foreach (var sample in day.Openings)
        {
            ArgumentNullException.ThrowIfNull(sample);
            var instrument = new Instrument(sample.Symbol, "XNAS", "USD", sample.TickUsd);
            if (sample.Symbol != instrument.Symbol || !samples.TryAdd(sample.Symbol, sample) ||
                sample.High % sample.TickUsd != 0 || sample.DelaySeconds < 0)
                throw new ArgumentException("Symbole, échelon ou délai incorrect.");
            var candle = new Candle(instrument, clock.OpenUtc, decision, decision.AddSeconds(sample.DelaySeconds),
                sample.Open, sample.High, sample.Low, sample.Close, sample.Volume);
            var signal = strategy.Evaluate(settings, candle, sample, clock.NowUtc);
            if (signal != null) signals.Add(signal);
            else
                events.Add(new SessionEvent(decision, sample.Symbol,
                    candle.IsAvailableAt(decision) ? "Filtered" : "Late"));
        }

        var pending = new Dictionary<string, EntrySignal>();
        foreach (var signal in 
                 signals.OrderByDescending(s => s.RelativeVolume).ThenBy(s => s.Symbol, StringComparer.Ordinal))
        {
            if (pending.Count < settings.MaxCandidates)
            {
                pending.Add(signal.Symbol, signal);
                events.Add(new SessionEvent(decision, signal.Symbol, "Armed", signal.TriggerUsd));
            }
            else
            {
                events.Add(new SessionEvent(decision, signal.Symbol, "RankExcluded"));
            }
        }

        var positions = new Dictionary<string, SimulatedPosition>();
        string? suspended = null;
        void Observe()
        {
            if (guard is null) return;
            var equity = book.AvailableCashUsd + book.UnsettledUsd +
                positions.Values.Sum(p => p.Mark * p.Size.Shares);
            var reason = guard.Observe(equity);
            if (reason != null && reason != suspended)
                events.Add(new(clock.NowUtc, "", "Suspended", Detail: reason));
            suspended = reason;
        }
        Observe();

        void Expire()
        {
            foreach (var symbol in pending.Keys) events.Add(new SessionEvent(expiry, symbol, "Expired"));
            pending.Clear();
        }

        // Les événements de même date sont traités dans l'ordre explicite du scénario.
        IEnumerable<QuoteSample> Replay()
        {
            if (guard is null) return day.Quotes;
            return Batches();
        }

        IEnumerable<QuoteSample> Batches()
        {
            // Le CSV multi-séances fournit un instantané par heure et par titre.
            foreach (var batch in day.Quotes.GroupBy(q => q.SecondsFromOpen))
            {
                foreach (var q in batch)
                    if (positions.TryGetValue(q.Symbol, out var held)) held.Update(q.PriceUsd);
                var ordered = batch.OrderByDescending(q => positions.ContainsKey(q.Symbol))
                    .ThenByDescending(q => pending.GetValueOrDefault(q.Symbol)?.RelativeVolume ?? 0)
                    .ThenBy(q => q.Symbol, StringComparer.Ordinal).ToArray();
                foreach (var q in ordered) yield return q;
            }
        }

        foreach (var quote in Replay())
        {
            ArgumentNullException.ThrowIfNull(quote);
            var time = clock.OpenUtc.AddSeconds(quote.SecondsFromOpen);
            if (time < clock.NowUtc || time >= clock.CloseUtc ||
                !samples.TryGetValue(quote.Symbol, out var sample) || quote.PriceUsd <= 0 ||
                quote.PriceUsd % sample.TickUsd != 0)
                throw new ArgumentException("Transaction synthétique invalide ou hors séquence.");
            if (time >= expiry) Expire();
            clock.AdvanceTo(time);
            var symbol = quote.Symbol;
            var price = quote.PriceUsd;
            if (positions.TryGetValue(symbol, out var position))
            {
                var size = position.Size;
                position.Update(price);
                Observe();
                var reason = exits.Evaluate(price, size.StopUsd, time, flatten);
                if (reason is null) continue;
                book.Close(symbol, price);
                positions.Remove(symbol);
                trades.Add(new ClosedTrade(symbol, size.Shares, position.Entry, price, size.StopUsd, size.CostsUsd,
                    (price - position.Entry) * size.Shares - size.CostsUsd, reason,
                    position.Mfe, position.Mae, (time - position.Opened).TotalMinutes));
                events.Add(new SessionEvent(time, symbol, reason, price, size.Shares));
            }
            else if (pending.TryGetValue(symbol, out var signal) && price >= signal.TriggerUsd)
            {
                pending.Remove(symbol);
                events.Add(new SessionEvent(time, symbol, "Breakout", price));
                if (suspended != null)
                {
                    events.Add(new(time, symbol, "Rejected", Detail: suspended));
                    continue;
                }
                var reservation = book.Reserve(symbol, new SizingInput(price, sample.AtrUsd, day.UsdPerEur,
                    book.AvailableCashUsd, book.OpenRiskEur, day.FixedRoundTripUsd, day.RoundTripBps, sample.TickUsd));
                if (!reservation.Approved)
                {
                    events.Add(new SessionEvent(time, symbol, "Rejected", Detail: reservation.Reason));
                    continue;
                }

                positions.Add(symbol, new SimulatedPosition(price, reservation.Size, time));
                events.Add(new SessionEvent(time, symbol, "Filled", price, reservation.Size.Shares));
                Observe();
            }
        }

        Expire();
        if (positions.Count > 0)
            throw new ArgumentException("Liquidation impossible, cours manquant pour " +
                                        string.Join(", ", positions.Keys));
        clock.AdvanceTo(clock.CloseUtc);
        events.Add(new SessionEvent(clock.NowUtc, "", "Closed"));
        var net = trades.Sum(t => t.NetUsd);
        if (book.AvailableCashUsd + book.UnsettledUsd != day.CashUsd + net || book.OpenRiskEur != 0)
            throw new InvalidOperationException("Échec du rapprochement de fin de séance.");
        return new SessionReport(day.Date, day.CashUsd, book.AvailableCashUsd, book.UnsettledUsd, net, book.OpenRiskEur,
            trades,
            events);
    }
}

