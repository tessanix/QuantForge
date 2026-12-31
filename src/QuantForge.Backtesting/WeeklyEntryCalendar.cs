namespace QuantForge.Backtesting;

// Limité au calendrier actions américain 2023 : chaque semaine représentée doit être complète.
internal static class WeeklyEntryCalendar
{
    public static HashSet<DateOnly> Validate(IEnumerable<DateOnly> dates)
    {
        var actual = dates.Distinct().Order().ToArray();
        if (actual.Length == 0 || actual.Any(d => d.Year != 2023))
            throw new ArgumentException("Le filtre hebdomadaire exige des séances 2023.");

        var calendar = Enumerable.Range(1, 12).SelectMany(UsEquities2023.Sessions).ToArray();
        static DateOnly Monday(DateOnly date) => date.AddDays(-((int)date.DayOfWeek + 6) % 7);
        var firstWeek = Monday(actual[0]);
        var lastWeek = Monday(actual[^1]);
        var expected = calendar.Where(d => Monday(d) >= firstWeek && Monday(d) <= lastWeek).ToArray();
        if (!actual.SequenceEqual(expected))
            throw new ArgumentException("Période hebdomadaire tronquée ou séance manquante.");

        return expected.GroupBy(Monday).Select(g => g.First()).ToHashSet();
    }
}
