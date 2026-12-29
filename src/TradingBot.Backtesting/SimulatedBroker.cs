using TradingBot.Core;

namespace TradingBot.Backtesting;

internal sealed class SimulatedBroker(OpeningRangeBreakoutSettings settings, SyntheticDay day, SessionClock clock,
    LossLimitMonitor? guard, IExitPolicy exits, DateTimeOffset expiry, DateTimeOffset flatten)
{
    private readonly RiskBook book = new(settings, day.CashUsd, day.UsdPerEur);
    private readonly List<SessionEvent> events = [new(clock.OpenUtc, "", "Open")];
    private readonly List<ClosedTrade> trades = [];
    private readonly Dictionary<string, EntrySignal> pending = new();
    private readonly Dictionary<string, SimulatedPosition> positions = new();
    private string? suspended;

    public void Record(SessionEvent item) => events.Add(item);

    public void Arm(EntrySignal signal)
    {
        if (pending.Count < settings.MaxCandidates)
        {
            pending.Add(signal.Symbol, signal);
            events.Add(new(clock.NowUtc, signal.Symbol, "Armed", signal.TriggerUsd));
        }
        else events.Add(new(clock.NowUtc, signal.Symbol, "RankExcluded"));
    }

    public void Observe()
    {
        if (guard is null) return;
        var equity = book.AvailableCashUsd + book.UnsettledUsd +
            positions.Values.Sum(p => p.Mark * p.Size.Shares);
        var reason = guard.Observe(equity);
        if (reason != null && reason != suspended)
            events.Add(new(clock.NowUtc, "", "Suspended", Detail: reason));
        suspended = reason;
    }

    public void Expire()
    {
        foreach (var symbol in pending.Keys) events.Add(new SessionEvent(expiry, symbol, "Expired"));
        pending.Clear();
    }

    // Les événements de même date sont traités dans l'ordre explicite du scénario.
    public IEnumerable<SyntheticPriceEvent> Replay()
    {
        if (guard is null) return day.Quotes;
        return Batches();
    }

    private IEnumerable<SyntheticPriceEvent> Batches()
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

    public void Process(SyntheticPriceEvent quote, SyntheticOpeningData sample)
    {
        var symbol = quote.Symbol;
        var price = quote.PriceUsd;
        if (positions.TryGetValue(symbol, out var position))
        {
            position.Update(price);
            Observe();
            var reason = exits.Evaluate(price, position.Size.StopUsd, clock.NowUtc, flatten);
            if (reason is null) return;
            book.Close(symbol, price);
            positions.Remove(symbol);
            trades.Add(position.Close(symbol, reason, clock.NowUtc));
            events.Add(new(clock.NowUtc, symbol, reason, price, position.Size.Shares));
        }
        else if (pending.TryGetValue(symbol, out var signal) && price >= signal.TriggerUsd)
        {
            pending.Remove(symbol);
            Fill(symbol, price, sample);
        }
    }

    private void Fill(string symbol, decimal price, SyntheticOpeningData sample)
    {
        var time = clock.NowUtc;
        events.Add(new SessionEvent(time, symbol, "Breakout", price));
        if (suspended != null)
        {
            events.Add(new(time, symbol, "Rejected", Detail: suspended));
            return;
        }
        var reservation = book.Reserve(symbol, new SizingInput(price, sample.AtrUsd, day.UsdPerEur,
            book.AvailableCashUsd, book.OpenRiskEur, day.FixedRoundTripUsd, day.RoundTripBps, sample.TickUsd));
        if (!reservation.Approved)
        {
            events.Add(new SessionEvent(time, symbol, "Rejected", Detail: reservation.Reason));
            return;
        }

        positions.Add(symbol, new SimulatedPosition(price, reservation.Size, time));
        events.Add(new SessionEvent(time, symbol, "Filled", price, reservation.Size.Shares));
        Observe();
    }

    public SessionReport Finish()
    {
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
