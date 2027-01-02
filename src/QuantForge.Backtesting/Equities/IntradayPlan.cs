using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

public sealed record IntradayPlan(
    string Strategy,
    int Variant,
    TimeOnly EntryStart,
    TimeOnly EntryEnd
) {
    private static readonly TimeOnly _open = new(9, 30);

    public void Validate()
    {
        if (Strategy is not ("VwapMeanReversion" or "TrendPullback") || Variant is < 0 or > 2)
            throw new ArgumentException("Stratégie ou variante inconnue.");
        if (EntryStart < new TimeOnly(9, 36) || EntryStart >= new TimeOnly(15, 55) ||
            EntryEnd > new TimeOnly(16, 0) || EntryEnd <= EntryStart ||
            EntryStart.Ticks % TimeSpan.TicksPerMinute != 0 || EntryEnd.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("Fenêtre d'entrée invalide, début de 09:36 à 15:54, fin au plus tard à 16:00, minutes entières.");
    }

    internal int? FirstEntry(HistoryRow row, SyntheticOpeningData opening, TimeOnly close)
    {
        if (opening.Open <= 5 || opening.AtrUsd <= 0.50m || opening.MeanDailyVolume < 1_000_000) return null;
        var bars = row.Minutes ?? throw new ArgumentException("Données minute requises.");
        Func<HistoricalMinuteBar, bool> observe = Strategy switch
        {
            "VwapMeanReversion" => new VwapMeanReversion(Variant).Observe,
            "TrendPullback" => new TrendPullback(Variant).Observe,
            _ => throw new ArgumentException("Stratégie inconnue.")
        };

        // La bougie d'indice i est terminée à l'ouverture de la minute i + 1.
        for (var i = 0; i + 1 < bars.Length; i++)
        {
            var entry = _open.AddMinutes(i + 1);
            if (entry >= EntryEnd || entry >= close.AddMinutes(-5)) break;
            if (observe(bars[i]) && entry >= EntryStart) return (i + 1) * 60;
        }
        return null;
    }
}
