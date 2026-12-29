using System.Globalization;

namespace QuantForge.Core;

// Feed observations in chronological order, including unrealized P&L and costs.
// Session dates use exchange local time. No external deposits or withdrawals.
// A lock blocks new entries only. Protective exits must remain available.
public sealed class LossLimitMonitor
{
    private readonly decimal dailyUsd, weeklyUsd, drawdown;
    private decimal peak, dayOpen, weekOpen;
    private DateOnly? session;
    private bool dayLocked, weekLocked, reviewRequired;

    public LossLimitMonitor(decimal initialUsd, decimal usdPerEur, decimal dailyLossEur,
        decimal weeklyLossEur, decimal drawdownFraction)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialUsd);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usdPerEur);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dailyLossEur);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weeklyLossEur);
        if (drawdownFraction is <= 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(drawdownFraction));
        dailyUsd = dailyLossEur * usdPerEur;
        weeklyUsd = weeklyLossEur * usdPerEur;
        drawdown = drawdownFraction;
        peak = initialUsd;
    }

    private static (int Year, int Week) Week(DateOnly date)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        return (ISOWeek.GetYear(midnight), ISOWeek.GetWeekOfYear(midnight));
    }

    public void BeginDay(DateOnly date, decimal equityUsd)
    {
        if (session is { } current && date < current)
            throw new ArgumentException("Séance antérieure à la séance courante.", nameof(date));
        if (session is null || Week(session.Value) != Week(date))
        {
            weekOpen = equityUsd;
            weekLocked = false;
        }
        if (session != date)
        {
            session = date;
            dayOpen = equityUsd;
            dayLocked = false;
        }
        Observe(equityUsd);
    }

    public string? Observe(decimal equityUsd)
    {
        if (session is null) throw new InvalidOperationException("Ouvrir une séance avant observation.");
        peak = Math.Max(peak, equityUsd);
        reviewRequired |= equityUsd <= peak * (1m - drawdown);
        weekLocked |= equityUsd <= weekOpen - weeklyUsd;
        dayLocked |= equityUsd <= dayOpen - dailyUsd;
        return reviewRequired ? "DrawdownLimit" : weekLocked ? "WeeklyLossLimit" :
            dayLocked ? "DailyLossLimit" : null;
    }
}
