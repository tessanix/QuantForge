using QuantForge.Core.Market;

namespace QuantForge.Backtesting;

public static class UsEquities2023
{
    public static IEnumerable<DateOnly> Sessions(int month)
    {
        for (var day = 1; day <= DateTime.DaysInMonth(2023, month); day++)
        {
            var date = new DateOnly(2023, month, day);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            if ((month, day) is (1, 2) or (1, 16) or (2, 20) or (4, 7) or (5, 29)
                or (6, 19) or (7, 4) or (9, 4) or (11, 23) or (12, 25)) continue;
            yield return date;
        }
    }

    public static SessionSchedule Schedule(DateOnly date)
    {
        if (date.Year != 2023 || !Sessions(date.Month).Contains(date))
            throw new ArgumentException($"Séance 2023 invalide : {date}.");
        var early = (date.Month, date.Day) is (7, 3) or (11, 24);
        var minutes = early ? 210 : 390;
        return new SessionSchedule(5, new TimeOnly(early ? 13 : 16, 0),
            Enumerable.Range(6, minutes - 6).Select(m => m * 60).ToArray());
    }
}

// Les produits de vente restent dans la valeur du compte, hors du pouvoir d'achat.
internal sealed class SettlementLedger
{
    private decimal _previous;
    private decimal _today;

    public decimal BeginSession(DateOnly date)
    {
        if (date != new DateOnly(2023, 10, 9))
        {
            _previous = _today;
            _today = 0;
        }
        return _previous + _today;
    }

    public void RecordSales(decimal proceedsUsd) => _today += proceedsUsd;
}
