using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>Construit des bougies M5 ES uniquement depuis des minutes closes et reçues.</summary>
public sealed class IctFiveMinuteAggregator
{
    private readonly List<Candle> _minutes = new(5);
    private Candle? _previous;
    private DateTimeOffset? _lastDecision;

    /// <summary>
    /// Ignore le début partiel d'un bloc et refuse les trous. L'appelant doit créer une
    /// nouvelle instance après une interruption ou un changement de contrat vérifié.
    /// La disponibilité de la bougie M5 est celle de sa dernière minute reçue.
    /// </summary>
    public Candle? Observe(Candle bar, DateTimeOffset decisionTime)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) || !bar.IsAvailableAt(decisionTime) ||
            new[] { bar.Open, bar.High, bar.Low, bar.Close }.Any(price => price % bar.Instrument.TickSize != 0))
            throw new ArgumentException("Minute ES entière, close et reçue requise.", nameof(bar));
        if (_lastDecision is { } lastDecision && decisionTime < lastDecision)
            throw new ArgumentException("Les décisions doivent rester chronologiques.", nameof(decisionTime));
        if (_previous is { } previous &&
            (previous.Instrument != bar.Instrument || previous.CloseTimeUtc != bar.OpenTimeUtc))
            throw new ArgumentException("Minute manquante, dupliquée ou instrument incompatible.", nameof(bar));

        _previous = bar;
        _lastDecision = decisionTime;
        if (_minutes.Count == 0 && bar.OpenTimeUtc.Minute % 5 != 0) return null;
        _minutes.Add(bar);
        if (_minutes.Count < 5) return null;

        var first = _minutes[0];
        var result = new Candle(first.Instrument, first.OpenTimeUtc, bar.CloseTimeUtc,
            _minutes.Max(m => m.AvailableAtUtc), first.Open, _minutes.Max(m => m.High),
            _minutes.Min(m => m.Low), bar.Close, _minutes.Sum(m => m.Volume));
        _minutes.Clear();
        return result;
    }
}
