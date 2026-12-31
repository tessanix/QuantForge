using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

public enum IctTrend { Range, Bullish, Bearish }

/// <summary>Extrême et instant de confirmation, prix en unités de l'instrument.</summary>
public sealed record IctSwing(DateTimeOffset ExtremeStartUtc, DateTimeOffset ConfirmedAtUtc, decimal Price);

public sealed record IctSwingTrendResult(IctTrend Trend, IReadOnlyList<IctSwing> Highs, IReadOnlyList<IctSwing> Lows);

/// <summary>
/// Retournements directionnels sur une fenêtre M5 achevée. Chaque extrême devient
/// utilisable à la disponibilité de sa bougie de confirmation, et non à sa date propre.
/// Les trous sont refusés ; la confirmation dans une seule bougie reste une convention OHLC.
/// </summary>
public static class IctSwingTrend
{
    public static IctSwingTrendResult? Evaluate(
        IReadOnlyList<Candle> window,
        DateTimeOffset decisionTime,
        decimal reversalFraction = 0.0002m,
        int maxSwingsPerSide = 4,
        decimal trendTolerance = 0m
    ) {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Count != 21 || reversalFraction is < 0 or >= 1 ||
            maxSwingsPerSide < 2 || trendTolerance is < 0 or >= 1)
            throw new ArgumentException("Fenêtre M5 ou paramètres ICT invalides.");

        for (var i = 0; i < window.Count; i++)
        {
            var candle = window[i] ?? throw new ArgumentException("Bougie M5 absente.");
            if (candle.CloseTimeUtc - candle.OpenTimeUtc != TimeSpan.FromMinutes(5) ||
                candle.OpenTimeUtc.UtcTicks % TimeSpan.FromMinutes(5).Ticks != 0 ||
                candle.Instrument.Symbol != "ES" || candle.Instrument.TickSize != 0.25m ||
                candle.Instrument != window[0].Instrument ||
                (i > 0 && window[i - 1].CloseTimeUtc != candle.OpenTimeUtc))
                throw new ArgumentException("Fenêtre M5 discontinue ou instruments différents.");
            if (!candle.IsAvailableAt(decisionTime)) return null;
        }

        // Ne pas examiner les prix d'une fenêtre qui n'est pas entièrement reçue.
        if (window.Any(c => c.Open % 0.25m != 0 || c.High % 0.25m != 0 ||
                            c.Low % 0.25m != 0 || c.Close % 0.25m != 0))
            throw new ArgumentException("Prix M5 ES hors échelon de 0,25 point.");

        var highs = new List<IctSwing>();
        var lows = new List<IctSwing>();
        var up = true;
        var high = window[0].High;
        var low = window[0].Low;
        var highIndex = 0;
        var lowIndex = 0;
        var knownThrough = window[0].AvailableAtUtc;
        for (var i = 0; i < window.Count; i++)
        {
            var candle = window[i];
            if (candle.AvailableAtUtc > knownThrough) knownThrough = candle.AvailableAtUtc;
            if (up)
            {
                if (candle.High > high)
                {
                    high = candle.High;
                    highIndex = i;
                }
                else if (candle.Low < high * (1 - reversalFraction))
                {
                    highs.Add(new IctSwing(window[highIndex].OpenTimeUtc, knownThrough, high));
                    up = false;
                    low = candle.Low;
                    lowIndex = i;
                }
            }
            else if (candle.Low < low)
            {
                low = candle.Low;
                lowIndex = i;
            }
            else if (candle.High > low * (1 + reversalFraction))
            {
                lows.Add(new IctSwing(window[lowIndex].OpenTimeUtc, knownThrough, low));
                up = true;
                high = candle.High;
                highIndex = i;
            }
        }

        var selectedHighs = highs.TakeLast(maxSwingsPerSide).ToArray();
        var selectedLows = lows.TakeLast(maxSwingsPerSide).ToArray();
        return new IctSwingTrendResult(DetermineTrend(selectedHighs, selectedLows, trendTolerance), selectedHighs, selectedLows);
    }

    private static IctTrend DetermineTrend(IctSwing[] highs, IctSwing[] lows, decimal tolerance)
    {
        if (highs.Length < 2 || lows.Length < 2) return IctTrend.Range;
        var highsUp = false;
        var lowsUp = false;
        var highsDown = false;
        var lowsDown = false;
        // Julia parcourt les couples en sens inverse, en alignant les indices à gauche.
        for (var i = Math.Min(highs.Length, lows.Length) - 2; i >= 0; i--)
        {
            highsUp |= highs[i + 1].Price >= highs[i].Price * (1 + tolerance);
            lowsUp |= lows[i + 1].Price >= lows[i].Price * (1 + tolerance);
            highsDown |= highs[i + 1].Price <= highs[i].Price * (1 - tolerance);
            lowsDown |= lows[i + 1].Price <= lows[i].Price * (1 - tolerance);
            if (highsUp && lowsUp) return IctTrend.Bullish;
            if (highsDown && lowsDown) return IctTrend.Bearish;
        }
        return IctTrend.Range;
    }
}
