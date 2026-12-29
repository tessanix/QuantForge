namespace QuantForge.Core;

/// <summary>Horloge de simulation. Le calendrier appelant fournit les jours ouverts et la clôture locale.</summary>
public sealed class SessionClock
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    public SessionClock(DateOnly date, TimeOnly closeNewYork)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            throw new ArgumentOutOfRangeException(nameof(date));
        var open = new TimeOnly(9, 30);
        if (closeNewYork <= open || closeNewYork > new TimeOnly(16, 0))
            throw new ArgumentOutOfRangeException(nameof(closeNewYork));

        OpenUtc = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(open), NewYork);
        CloseUtc = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(closeNewYork), NewYork);
        NowUtc = OpenUtc;
    }

    public DateTimeOffset OpenUtc { get; }
    public DateTimeOffset CloseUtc { get; }
    public DateTimeOffset NowUtc { get; private set; }

    public void AdvanceTo(DateTimeOffset instant)
    {
        if (instant < NowUtc || instant > CloseUtc)
            throw new ArgumentOutOfRangeException(nameof(instant));
        NowUtc = instant.ToUniversalTime();
    }
}