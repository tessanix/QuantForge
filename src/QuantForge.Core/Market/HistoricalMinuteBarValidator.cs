namespace QuantForge.Core.Market;

/// <summary>Barre brute non validée. Les prix sont exprimés dans la devise du titre.</summary>
public sealed record HistoricalMinuteBar(
    string Symbol,
    DateTimeOffset Start,
    DateTimeOffset End,
    DateTimeOffset AvailableAt,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume);

public sealed record MinuteBarIssue(string Code, string Symbol, DateTimeOffset? Start);

/// <summary>Validation d'une séance fournie par le calendrier appelant, intervalle de fin exclu.</summary>
public static class HistoricalMinuteBarValidator
{
    /// <summary>
    /// Les absences sont des alertes de couverture, pas la preuve de données perdues.
    /// Les horaires d'ouverture, de clôture et de disponibilité doivent provenir de sources fiables.
    /// </summary>
    public static IReadOnlyList<MinuteBarIssue> Validate(
        string symbol,
        DateTimeOffset sessionOpen,
        DateTimeOffset sessionClose,
        IEnumerable<HistoricalMinuteBar> bars,
        DateTimeOffset? knownAt = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentNullException.ThrowIfNull(bars);
        var open = sessionOpen.ToUniversalTime();
        var close = sessionClose.ToUniversalTime();
        if (close <= open || (close - open).Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ArgumentException("La séance doit couvrir un nombre entier de minutes.");

        var issues = new List<MinuteBarIssue>();
        var seen = new HashSet<DateTimeOffset>();
        foreach (var bar in bars)
        {
            ArgumentNullException.ThrowIfNull(bar);
            var start = bar.Start.ToUniversalTime();
            var end = bar.End.ToUniversalTime();
            if (!string.Equals(symbol, bar.Symbol, StringComparison.Ordinal))
            {
                issues.Add(new("UnexpectedSymbol", bar.Symbol, start));
                continue;
            }

            var validInterval = start >= open && start < close &&
                (start - open).Ticks % TimeSpan.TicksPerMinute == 0 &&
                end == start.AddMinutes(1);
            if (!validInterval)
            {
                issues.Add(new("InvalidInterval", symbol, start));
                continue;
            }

            if (!seen.Add(start))
                issues.Add(new("Duplicate", symbol, start));
            if (bar.Open <= 0 || bar.Low <= 0 || bar.High < Math.Max(bar.Open, bar.Close) ||
                bar.Low > Math.Min(bar.Open, bar.Close) || bar.Volume < 0)
                issues.Add(new("InvalidOhlcv", symbol, start));
            if (bar.AvailableAt < bar.End)
                issues.Add(new("InvalidAvailability", symbol, start));
            if (knownAt.HasValue && bar.AvailableAt > knownAt.Value)
                issues.Add(new("NotYetAvailable", symbol, start));
        }

        for (var minute = open; minute < close; minute = minute.AddMinutes(1))
            if (!seen.Contains(minute))
                issues.Add(new("MissingMinute", symbol, minute));

        return issues;
    }
}
