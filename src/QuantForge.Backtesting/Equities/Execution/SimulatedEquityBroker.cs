using QuantForge.Backtesting.Exploration;
using QuantForge.Core;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

internal sealed class SimulatedEquityBroker(
    OpeningRangeBreakoutSettings settings,
    SyntheticDay day,
    SessionClock clock,
    LossLimitMonitor? guard,
    IExitPolicy exits,
    DateTimeOffset expiry,
    DateTimeOffset flatten,
    EquityReduction? reduction
) {
    private readonly RiskBook _book = new(settings, day.CashUsd, day.UsdPerEur);
    private readonly List<SessionEvent>? _events = reduction is null ? [new(clock.OpenUtc, "", "Open")] : null;
    private readonly Dictionary<string, EntrySignal> _pending = new();
    private readonly Dictionary<string, SimulatedEquityPosition> _positions = new();
    private readonly List<ClosedTrade>? _trades = reduction is null ? [] : null;
    private decimal _netUsd;
    private string? _suspended;
    private int _intradayCandidates;

    public bool RecordsEvents => _events is not null;

    public void Record(SessionEvent item)
    {
        _events?.Add(item);
    }

    public void Arm(EntrySignal signal)
    {
        if (_pending.Count < settings.MaxCandidates)
        {
            _pending.Add(signal.Symbol, signal);
            _events?.Add(new SessionEvent(clock.NowUtc, signal.Symbol, "Armed", signal.TriggerUsd)
                { Indicators = signal.Indicators });
        }
        else
        {
            _events?.Add(new SessionEvent(clock.NowUtc, signal.Symbol, "RankExcluded")
                { Indicators = signal.Indicators, Reasons = ["CandidateLimitReached"] });
        }
    }

    public void Observe()
    {
        if (guard is null) return;
        var equity = day.PendingSettlementUsd + _book.AvailableCashUsd + _book.UnsettledUsd +
                     _positions.Values.Sum(p => p.Mark * p.Size.Shares);
        var reason = guard.Observe(equity);
        if (reason != null && reason != _suspended)
        {
            if (reason == "DrawdownLimit") reduction?.RecordDrawdown();
            _events?.Add(new SessionEvent(clock.NowUtc, "", "Suspended", Detail: reason)
            {
                Risk = new RiskSnapshot(equity, guard.PeakUsd, (guard.PeakUsd - equity) / guard.PeakUsd)
            });
        }
        _suspended = reason;
    }

    public void Expire()
    {
        if (_events is not null)
            foreach (var symbol in _pending.Keys) _events.Add(new SessionEvent(expiry, symbol, "Expired"));
        _pending.Clear();
    }

    // A minute low is known only at the end of the bar. Process it before marking the next opens.
    private readonly Queue<MinuteObservation> _minutes = new();
    private readonly Dictionary<string, DateTimeOffset> _nextOpen = new();

    private sealed record MinuteObservation(
        DateTimeOffset End,
        string Symbol,
        decimal Low,
        decimal Tick,
        decimal SlippageBps);

    private void CompleteMinutes(DateTimeOffset through)
    {
        while (_minutes.TryPeek(out var minute) && minute.End <= through)
        {
            _minutes.Dequeue();
            clock.AdvanceTo(minute.End);
            var position = _positions[minute.Symbol];
            if (minute.Low <= position.ActiveStopUsd)
            {
                // The mark still holds this minute's opening print, even on the entry bar.
                var price = day.StopFill == "StopPrice" ? Math.Min(position.ActiveStopUsd, position.Mark) : minute.Low;
                var fill = ExecutionPrice.Sell(price, minute.Tick, minute.SlippageBps);
                Close(minute.Symbol, "Stop", fill, day.StopFill);
            }
            else
            {
                if (day.ExitMode == "NearStopTarget1R") position.ObserveCompletedLow(minute.Low);
                position.RecordExcursion(minute.Low);
            }
        }
    }

    public IEnumerable<SyntheticPriceEvent> Replay()
    {
        if (guard is null)
        {
            foreach (var quote in day.Quotes)
            {
                ArgumentNullException.ThrowIfNull(quote);
                CompleteMinutes(clock.OpenUtc.AddSeconds(quote.SecondsFromOpen));
                yield return quote;
            }
        }
        else
        {
            foreach (var batch in day.Quotes.GroupBy(q => q.SecondsFromOpen))
            {
                CompleteMinutes(clock.OpenUtc.AddSeconds(batch.Key));
                foreach (var q in batch)
                    if (_positions.TryGetValue(q.Symbol, out var held))
                        held.Update(q.PriceUsd);
                var ordered = batch.OrderByDescending(q => _positions.ContainsKey(q.Symbol))
                    .ThenByDescending(q => q.EntryPriority ?? _pending.GetValueOrDefault(q.Symbol)?.RelativeVolume ?? 0)
                    .ThenBy(q => q.Symbol, StringComparer.Ordinal).ToArray();
                foreach (var q in ordered) yield return q;
            }
        }
        CompleteMinutes(clock.CloseUtc);
    }

    public void Process(SyntheticPriceEvent quote, SyntheticOpeningData sample)
    {
        var symbol = quote.Symbol;
        var price = quote.PriceUsd;
        if (quote.SlippageBps is < 0 or >= 10_000)
            throw new ArgumentException("Glissement invalide.");
        if (quote.LowUsd is decimal low && (low <= 0 || low > price + sample.TickUsd / 2 ||
            quote.SecondsFromOpen % 60 != 0 || clock.NowUtc.AddMinutes(1) > clock.CloseUtc))
            throw new ArgumentException("Plus bas minute incompatible avec le prix ou l'heure.");

        if (_nextOpen.GetValueOrDefault(symbol) > clock.NowUtc)
            throw new ArgumentException("Observation superposée à une minute en cours.");
        if (quote.LowUsd.HasValue) _nextOpen[symbol] = clock.NowUtc.AddMinutes(1);

        if (_positions.TryGetValue(symbol, out var position))
        {
            position.Update(price);
            Observe();
            var reason = exits.Evaluate(price, position.ActiveStopUsd, clock.NowUtc, flatten)
                         ?? position.AdditionalExit(day.ExitMode, clock.NowUtc);
            if (reason != null)
            {
                Close(symbol, reason, ExecutionPrice.Sell(price, sample.TickUsd, quote.SlippageBps));
                return;
            }
            if (day.ExitMode == "Trailing" && position.RaiseStop(sample.TickUsd))
                _events?.Add(new SessionEvent(clock.NowUtc, symbol, "StopRaised", position.ActiveStopUsd));
            if (day.ExitMode == "NearStopTarget1R" && position.RaiseNearStopProtection(sample.TickUsd))
                _events?.Add(new SessionEvent(clock.NowUtc, symbol, "StopRaised", position.ActiveStopUsd));
        }
        else if (quote.EntryPriority.HasValue)
        {
            if (_intradayCandidates >= settings.MaxCandidates)
            {
                _events?.Add(new SessionEvent(clock.NowUtc, symbol, "RankExcluded", price)
                {
                    Reasons = ["CandidateLimitReached"],
                    OpeningRelativeVolume = quote.EntryPriority
                });
                return;
            }
            _intradayCandidates++;
            Fill(quote, sample);
        }
        else if (_pending.TryGetValue(symbol, out var signal) && price >= signal.TriggerUsd)
        {
            _pending.Remove(symbol);
            Fill(quote, sample);
        }

        if (quote.LowUsd is decimal minimum && _positions.ContainsKey(symbol))
            _minutes.Enqueue(new MinuteObservation(clock.NowUtc.AddMinutes(1), symbol, minimum,
                sample.TickUsd, quote.SlippageBps));
    }

    private void Close(
        string symbol,
        string reason,
        decimal fill,
        string? detail = null
    ) {
        var position = _positions[symbol];
        position.Update(fill);
        _book.Close(symbol, fill);
        _positions.Remove(symbol);
        var trade = position.Close(symbol, reason, clock.NowUtc);
        _netUsd += trade.NetUsd;
        _trades?.Add(trade);
        reduction?.RecordTrade(day.Date, trade, position.Opened, clock.NowUtc);
        _events?.Add(new SessionEvent(clock.NowUtc, symbol, reason, fill, position.Size.Shares, detail));
        Observe();
    }

    private void Fill(SyntheticPriceEvent quote, SyntheticOpeningData sample)
    {
        var symbol = quote.Symbol;
        var price = ExecutionPrice.Buy(quote.PriceUsd, sample.TickUsd, quote.SlippageBps);
        var time = clock.NowUtc;
        _events?.Add(new SessionEvent(time, symbol, day.Intraday ? "Signal" : "Breakout", quote.PriceUsd)
        {
            OpeningRelativeVolume = quote.EntryPriority
        });
        if (_suspended != null)
        {
            _events?.Add(new SessionEvent(time, symbol, "Rejected", Detail: _suspended));
            return;
        }

        var reservation = _book.Reserve(symbol, new SizingInput(price, sample.AtrUsd, day.UsdPerEur,
            _book.AvailableCashUsd, _book.OpenRiskEur, day.FixedRoundTripUsd, day.RoundTripBps, sample.TickUsd)
            { ExitSlippageBps = quote.SlippageBps });
        if (!reservation.Approved)
        {
            _events?.Add(new SessionEvent(time, symbol, "Rejected", Detail: reservation.Reason));
            return;
        }

        var position = new SimulatedEquityPosition(price, reservation.Size, time);
        position.Update(quote.PriceUsd);
        _positions.Add(symbol, position);
        _events?.Add(new SessionEvent(time, symbol, "Filled", price, reservation.Size.Shares));
        Observe();
    }

    public SessionOutcome Finish()
    {
        Expire();
        if (_positions.Count > 0)
            throw new ArgumentException("Liquidation impossible, cours manquant pour " +
                                        string.Join(", ", _positions.Keys));
        clock.AdvanceTo(clock.CloseUtc);
        _events?.Add(new SessionEvent(clock.NowUtc, "", "Closed"));
        if (_book.AvailableCashUsd + _book.UnsettledUsd != day.CashUsd + _netUsd || _book.OpenRiskEur != 0)
            throw new InvalidOperationException("Échec du rapprochement de fin de séance.");
        var report = _events is null ? null : new SessionReport(day.Date, day.CashUsd,
            _book.AvailableCashUsd, _book.UnsettledUsd, _netUsd, _book.OpenRiskEur, _trades!, _events);
        return new SessionOutcome(_book.AvailableCashUsd, _book.UnsettledUsd, _netUsd, report);
    }
}
