using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>Une instance par titre et séance, alimentée avec les minutes validées dès l'ouverture.</summary>
public sealed class TrendPullback(int variant)
{
    private readonly int _variant = variant is >= 0 and <= 2
        ? variant
        : throw new ArgumentOutOfRangeException(nameof(variant));

    private readonly Ema _fast = new(9);
    private readonly Ema _slow = new(20);
    private decimal _priceVolume;
    private decimal _volume;
    private HistoricalMinuteBar? _previous;

    private decimal PullbackLevel => _variant == 1 ? _slow.Value : _fast.Value;

    public bool Observe(HistoricalMinuteBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        var previous = _previous;
        if (bar.AvailableAt != bar.End || bar.End != bar.Start.AddMinutes(1) ||
            previous is not null && (previous.Symbol != bar.Symbol || previous.End != bar.Start))
            throw new ArgumentException("Minute non disponible ou hors séquence.", nameof(bar));

        var wasPullback = previous is not null && _slow.Ready && _fast.Value > _slow.Value &&
                          previous.Close <= PullbackLevel;
        var volumeConfirmed = _variant != 2 || previous is not null && bar.Volume > previous.Volume;

        _previous = bar;
        _fast.Add(bar.Close);
        _slow.Add(bar.Close);
        _priceVolume += (bar.High + bar.Low + bar.Close) * bar.Volume / 3m;
        _volume += bar.Volume;

        if (!wasPullback || !volumeConfirmed || bar.Volume <= 0 || _fast.Value <= _slow.Value) return false;

        return bar.Close > bar.Open && bar.Close > PullbackLevel && bar.Close > _priceVolume / _volume;
    }

    private sealed class Ema(int period)
    {
        private int _count;
        private decimal _sum;
        public decimal Value { get; private set; }
        public bool Ready => _count >= period;

        public void Add(decimal price)
        {
            if (Ready)
            {
                Value += 2m * (price - Value) / (period + 1);
                return;
            }

            _sum += price;
            if (++_count == period) Value = _sum / period;
        }
    }
}
