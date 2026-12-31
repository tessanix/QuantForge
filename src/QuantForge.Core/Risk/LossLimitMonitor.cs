using System.Globalization;

namespace QuantForge.Core.Risk;

// Feed observations in chronological order, including unrealized P&L and costs.
// Session dates use exchange local time. No external deposits or withdrawals.
// A lock blocks new entries only. Protective exits must remain available.
public sealed class LossLimitMonitor
{
    private readonly decimal _dailyUsd, _weeklyUsd, _drawdown;
    private readonly bool _drawdownLimitEnabled;
    private bool _dayLocked, _weekLocked, _reviewRequired;
    private decimal _peak, _dayOpen, _weekOpen;
    private DateOnly? _session;

    public decimal PeakUsd => _peak;

    public LossLimitMonitor(
        decimal initialUsd,
        decimal usdPerEur,
        decimal dailyLossEur,
        decimal weeklyLossEur,
        decimal drawdownFraction,
        bool drawdownLimitEnabled = true
    ) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialUsd);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usdPerEur);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dailyLossEur);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(weeklyLossEur);
        if (drawdownFraction is <= 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(drawdownFraction));
        _dailyUsd = dailyLossEur * usdPerEur;
        _weeklyUsd = weeklyLossEur * usdPerEur;
        _drawdown = drawdownFraction;
        _drawdownLimitEnabled = drawdownLimitEnabled;
        _peak = initialUsd;
    }

    private static (int Year, int Week) Week(DateOnly date)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        return (ISOWeek.GetYear(midnight), ISOWeek.GetWeekOfYear(midnight));
    }

    public void BeginDay(DateOnly date, decimal equityUsd)
    {
        if (_session is { } current && date < current)
            throw new ArgumentException("Séance antérieure à la séance courante.", nameof(date));
        if (_session is null || Week(_session.Value) != Week(date))
        {
            _weekOpen = equityUsd;
            _weekLocked = false;
        }

        if (_session != date)
        {
            _session = date;
            _dayOpen = equityUsd;
            _dayLocked = false;
        }

        Observe(equityUsd);
    }

    public string? Observe(decimal equityUsd)
    {
        if (_session is null) throw new InvalidOperationException("Ouvrir une séance avant observation.");
        _peak = Math.Max(_peak, equityUsd);
        _reviewRequired |= _drawdownLimitEnabled && equityUsd <= _peak * (1m - _drawdown);
        _weekLocked |= equityUsd <= _weekOpen - _weeklyUsd;
        _dayLocked |= equityUsd <= _dayOpen - _dailyUsd;
        return _reviewRequired ? "DrawdownLimit" :
            _weekLocked ? "WeeklyLossLimit" :
            _dayLocked ? "DailyLossLimit" : null;
    }
}
