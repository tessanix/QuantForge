using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>Volatilité ICT en points : moyenne simple de 14 true ranges M5 causaux.</summary>
public sealed class IctFiveMinuteAtr
{
    private const int Period = 14;
    private readonly Queue<decimal> _ranges = new();
    private Candle? _previous;
    private DateTimeOffset? _lastDecision;
    private decimal _sum;

    /// <summary>
    /// La première bougie utilise high-low. Une interruption vérifiée peut être autorisée ;
    /// le true range de reprise conserve alors la clôture précédente et mesure le gap.
    /// </summary>
    public decimal? Observe(Candle bar, DateTimeOffset decisionTime, bool scheduledBreak = false)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(5) ||
            bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            bar.OpenTimeUtc.Minute % 5 != 0 || !bar.IsAvailableAt(decisionTime) ||
            new[] { bar.Open, bar.High, bar.Low, bar.Close }.Any(price => price % bar.Instrument.TickSize != 0))
            throw new ArgumentException("Bougie M5 ES terminée et reçue requise.", nameof(bar));
        if (_lastDecision is { } last && decisionTime < last)
            throw new ArgumentException("Les décisions doivent rester chronologiques.", nameof(decisionTime));
        if (_previous is { } previous && (previous.Instrument != bar.Instrument ||
            bar.OpenTimeUtc < previous.CloseTimeUtc ||
            (!scheduledBreak && bar.OpenTimeUtc != previous.CloseTimeUtc)))
            throw new ArgumentException("Chronologie ou continuité M5 invalide.", nameof(bar));

        var close = _previous?.Close ?? bar.Open;
        var range = Math.Max(bar.High, close) - Math.Min(bar.Low, close);
        _ranges.Enqueue(range);
        _sum += range;
        if (_ranges.Count > Period) _sum -= _ranges.Dequeue();
        _previous = bar;
        _lastDecision = decisionTime;
        return _ranges.Count == Period ? _sum / Period : null;
    }
}
