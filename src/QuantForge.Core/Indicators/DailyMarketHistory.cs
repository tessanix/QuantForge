namespace QuantForge.Core.Indicators;

/// <summary>Une instance par instrument et durée d’ouverture. Ajouter les séances une fois terminées.</summary>
public sealed class DailyMarketHistory
{
    private readonly int _period;
    private readonly Queue<(long Daily, long Opening)> _volumes = new();
    private DateOnly? _lastDate;
    private decimal _previousClose, _dailySum, _openingSum, _atr, _initialRangeSum;

    public DailyMarketHistory(int period)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(period);
        _period = period;
    }

    public bool IsReady => _volumes.Count == _period;
    public decimal AtrUsd => ReadyValue(_atr);
    public decimal MeanOpeningVolume => ReadyValue(_openingSum) / _period;
    public decimal MeanDailyVolume => ReadyValue(_dailySum) / _period;

    private decimal ReadyValue(decimal value)
    {
        return IsReady ? value : throw new InvalidOperationException("Historique quotidien insuffisant.");
    }

    public void Add(
        DateOnly date,
        decimal high,
        decimal low,
        decimal close,
        long volume,
        long openingVolume
    ) {
        if (_lastDate.HasValue && date <= _lastDate.Value)
            throw new ArgumentException("Les dates doivent être strictement croissantes.", nameof(date));
        if (low <= 0 || close < low || close > high)
            throw new ArgumentException("Cours quotidiens incohérents.");
        ArgumentOutOfRangeException.ThrowIfNegative(volume);
        if (openingVolume < 0 || openingVolume > volume)
            throw new ArgumentOutOfRangeException(nameof(openingVolume));

        var range = _lastDate.HasValue
            ? Math.Max(high, _previousClose) - Math.Min(low, _previousClose)
            : high - low;
        if (IsReady)
        {
            _atr = ((_period - 1) * _atr + range) / _period;
            var oldest = _volumes.Dequeue();
            _dailySum -= oldest.Daily;
            _openingSum -= oldest.Opening;
        }
        else
        {
            _initialRangeSum += range;
            if (_volumes.Count == _period - 1)
                _atr = _initialRangeSum / _period;
        }

        _volumes.Enqueue((volume, openingVolume));
        _dailySum += volume;
        _openingSum += openingVolume;
        _previousClose = close;
        _lastDate = date;
    }
}