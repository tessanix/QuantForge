using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>ES 53 causal. Une instance par série. Les pauses doivent être confirmées par le calendrier appelant.</summary>
public sealed class IchimokuIndicators(TimeZoneInfo strategyZone)
{
    private readonly Cloud _minute = new(1);
    private readonly Cloud _five = new(5);
    private readonly Cloud _quarter = new(15);
    private readonly Queue<decimal> _ranges = new();
    private Candle? _previous;

    public IchimokuSnapshot? Observe(
        Candle bar,
        Candle? priorSession,
        DateTimeOffset decisionTime,
        bool scheduledBreak = false
    ) {
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) ||
            bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 || !bar.IsAvailableAt(decisionTime))
            throw new ArgumentException("Minute ES terminée et reçue requise.");
        if (_previous is { } last &&
            (bar.Instrument != last.Instrument || bar.OpenTimeUtc < last.CloseTimeUtc ||
             bar.AvailableAtUtc < last.AvailableAtUtc || (!scheduledBreak && bar.OpenTimeUtc != last.CloseTimeUtc)))
            throw new ArgumentException("Chronologie ou continuité ES invalide.");
        if (priorSession is not null && (priorSession.Instrument != bar.Instrument ||
            priorSession.CloseTimeUtc > bar.OpenTimeUtc || !priorSession.IsAvailableAt(decisionTime)))
            throw new ArgumentException("Séance de référence future ou incompatible.");

        var time = TimeZoneInfo.ConvertTime(bar.OpenTimeUtc, strategyZone);
        if (_previous?.CloseTimeUtc != bar.OpenTimeUtc)
        {
            _five.DiscardPartial();
            _quarter.DiscardPartial();
        }
        var previousClose = _previous?.Close ?? bar.Open;
        _ranges.Enqueue(Math.Max(bar.High, previousClose) - Math.Min(bar.Low, previousClose));
        if (_ranges.Count > 14) _ranges.Dequeue();
        var previousTenkan = _minute.Tenkan;
        // La minute courante ne contribue aux séries supérieures qu’après cette décision.
        var five = _five.SpanB;
        var quarter = _quarter.SpanB;
        _minute.Push(bar, time.Minute);
        _five.Push(bar, time.Minute);
        _quarter.Push(bar, time.Minute);
        _previous = bar;
        if (priorSession is null || five is null || quarter is null || _minute.PastCloud is null)
            return null;

        var high = priorSession.High;
        var low = priorSession.Low;
        var pivot = (high + low + priorSession.Close) / 3;
        var width = high - low;
        var past = _minute.PastCloud.Value;
        return new(time, bar.AvailableAtUtc > priorSession.AvailableAtUtc ? bar.AvailableAtUtc : priorSession.AvailableAtUtc,
            bar.Open, bar.Close, _ranges.Average(), _minute.Tenkan, previousTenkan, _minute.Kijun,
            _minute.SpanA, _minute.SpanB!.Value, five.Value, quarter.Value, past.A, past.B,
            [pivot - 2 * width, pivot - width, 2 * pivot - high, pivot,
             2 * pivot - low, pivot + width, pivot + 2 * width]);
    }

    private sealed class Cloud(int minutes)
    {
        private readonly List<(decimal High, decimal Low)> _bars = new(52);
        private readonly Queue<(decimal A, decimal B)> _spans = new();
        private int _count;
        private decimal _high, _low;

        public decimal Tenkan { get; private set; }
        public decimal Kijun { get; private set; }
        public decimal SpanA { get; private set; }
        public decimal? SpanB { get; private set; }
        public (decimal A, decimal B)? PastCloud { get; private set; }

        public void DiscardPartial() => _count = 0;

        public void Push(Candle bar, int minute)
        {
            if (minute % minutes == 0)
            {
                _count = 0;
                _high = bar.High;
                _low = bar.Low;
            }
            if (_count != minute % minutes) return;
            _high = Math.Max(_high, bar.High);
            _low = Math.Min(_low, bar.Low);
            if (++_count != minutes) return;
            if (_bars.Count == 52) _bars.RemoveAt(0);
            _bars.Add((_high, _low));
            if (_bars.Count < 52) return;
            Tenkan = Midpoint(9);
            Kijun = Midpoint(26);
            _spans.Enqueue(((Tenkan + Kijun) / 2, Midpoint(52)));
            if (_spans.Count > 53) _spans.Dequeue();
            if (_spans.Count >= 27) (SpanA, SpanB) = _spans.ElementAt(_spans.Count - 27);
            if (_spans.Count == 53) PastCloud = _spans.Peek();
        }

        private decimal Midpoint(int period)
        {
            var high = decimal.MinValue;
            var low = decimal.MaxValue;
            for (var i = _bars.Count - period; i < _bars.Count; i++)
            {
                high = Math.Max(high, _bars[i].High);
                low = Math.Min(low, _bars[i].Low);
            }
            return (high + low) / 2;
        }
    }
}
