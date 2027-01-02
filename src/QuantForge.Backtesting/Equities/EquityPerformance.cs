namespace QuantForge.Backtesting;

/// <summary>Ratios en fractions. Résultats par opération après frais, drawdown aux clôtures.</summary>
public sealed record EquityPerformance(
    int SessionCount,
    int TradeCount,
    decimal GrossUsd,
    decimal FeesUsd,
    decimal NetUsd,
    decimal? WinRate,
    decimal? ProfitFactor,
    decimal? ExpectancyUsd,
    decimal MaxDrawdownUsd,
    decimal MaxDrawdownFraction,
    double? Sharpe,
    double? Sortino,
    decimal? AverageMfeUsd,
    decimal? AverageMaeUsd,
    double? AverageDurationMinutes)
{
    public static EquityPerformance Calculate(IReadOnlyList<SessionReport> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        var trades = sessions.SelectMany(day => day.Trades).ToArray();
        var fees = trades.Sum(t => t.FeesUsd);
        var net = sessions.Sum(day => day.NetUsd);
        var wins = trades.Where(t => t.NetUsd > 0).ToArray();
        var losses = -trades.Where(t => t.NetUsd < 0).Sum(t => t.NetUsd);
        var peak = sessions.Count > 0 ? sessions[0].InitialUsd : 0m;
        decimal drawdown = 0, fraction = 0;
        double mean = 0, squaredDeviations = 0, downside = 0;
        for (var i = 0; i < sessions.Count; i++)
        {
            var day = sessions[i];
            if (day.InitialUsd <= 0 || (i > 0 && day.Date <= sessions[i - 1].Date))
                throw new ArgumentException("Capital positif et séances chronologiques uniques requis.",
                    nameof(sessions));
            var equity = day.InitialUsd + day.NetUsd;
            peak = Math.Max(peak, equity);
            drawdown = Math.Max(drawdown, peak - equity);
            fraction = Math.Max(fraction, (peak - equity) / peak);

            // Rendements journaliers nets, y compris les journées sans opération.
            var r = (double)(day.NetUsd / day.InitialUsd);
            var delta = r - mean;
            mean += delta / (i + 1);
            squaredDeviations += delta * (r - mean);
            if (r < 0) downside += r * r;
        }

        // Taux sans risque et rendement cible nuls, 252 séances par an.
        var n = sessions.Count;
        var annual = mean * Math.Sqrt(252);
        return new EquityPerformance(n, trades.Length, net + fees, fees, net,
            trades.Length == 0 ? null : (decimal)wins.Length / trades.Length,
            losses == 0 ? null : wins.Sum(t => t.NetUsd) / losses,
            trades.Length == 0 ? null : net / trades.Length,
            drawdown, fraction,
            n >= 2 && squaredDeviations > 0 ? annual / Math.Sqrt(squaredDeviations / (n - 1)) : null,
            n >= 2 && downside > 0 ? annual / Math.Sqrt(downside / n) : null,
            trades.Length == 0 ? null : trades.Average(t => t.MfeUsd),
            trades.Length == 0 ? null : trades.Average(t => t.MaeUsd),
            trades.Length == 0 ? null : trades.Average(t => t.DurationMinutes));
    }
}