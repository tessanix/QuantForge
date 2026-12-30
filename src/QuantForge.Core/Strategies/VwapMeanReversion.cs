using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>Une instance par titre et séance, alimentée par les minutes validées et terminées.</summary>
public sealed class VwapMeanReversion(int variant)
{
    private readonly decimal _distance = variant switch
    {
        0 => 0.005m,
        1 => 0.0025m,
        2 => 0.0075m,
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };

    private decimal _weightedPriceSum;
    private decimal _totalVolume;
    private decimal? _previousCloseBelowBand;

    public bool Observe(HistoricalMinuteBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        ArgumentOutOfRangeException.ThrowIfNegative(bar.Volume);
        if (bar.Volume == 0)
        {
            _previousCloseBelowBand = null;
            return false;
        }

        // Les données minute ne donnent pas le prix de chaque transaction.
        _weightedPriceSum += (bar.High + bar.Low + bar.Close) * bar.Volume;
        _totalVolume += bar.Volume;
        var vwap = _weightedPriceSum / (3 * _totalVolume);
        var lowerBand = vwap * (1 - _distance);

        var rebound = _previousCloseBelowBand is decimal previous && bar.Close > previous &&
                      bar.Close > lowerBand && bar.Close < vwap;
        _previousCloseBelowBand = bar.Close <= lowerBand ? bar.Close : null;
        return rebound;
    }
}
