using System.Globalization;
using QuantForge.Core.Market;

namespace QuantForge.Core.Strategies;

/// <summary>Une pause [StartUtc, EndUtc[ attestée ou supposée par le calendrier appelant.</summary>
public sealed record IctContextBreak(DateTimeOffset StartUtc, DateTimeOffset EndUtc);

/// <summary>
/// Séance complète selon le calendrier fourni. Les frontières hebdomadaires et la date
/// de transaction sont déclarées par l'appelant, pas déduites des prix observés.
/// </summary>
public sealed record IctContextSession(
    DateOnly TradingDate,
    DateTimeOffset OpenUtc,
    DateTimeOffset CloseUtc,
    DateTimeOffset ScheduleKnownAtUtc,
    bool StartsWeek,
    bool EndsWeek,
    IReadOnlyList<IctContextBreak> Breaks);

public enum IctCalendarBasis { Hypothetical, Attested }

/// <summary>Références disponibles après réception de CurrentM5, sans observation ultérieure.</summary>
public sealed record IctContextSnapshot(
    Candle CurrentM5,
    Candle PartialH4,
    Candle SinceMidnight,
    Candle PreviousDay,
    Candle? EarlierDay,
    Candle PreviousWeek,
    IctCalendarBasis CalendarBasis);

/// <summary>
/// Agrège des M5 ES déjà closes selon un calendrier explicitement fourni et disponible
/// avant chaque séance. La validité du calendrier, les droits et l'échéance sont à la charge
/// de l'appelant ; une nouvelle instance est requise à tout changement de contrat.
/// </summary>
public sealed class IctContextAggregator
{
    private static readonly TimeZoneInfo _newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private readonly IctContextSession[] _sessions;
    private readonly IctCalendarBasis _basis;
    private readonly List<Slot> _slots = [];
    private int _next;
    private Instrument? _instrument;
    private DateTimeOffset? _lastDecision;
    private Aggregate? _day, _week, _h4, _midnight;
    private Candle? _previousDay, _earlierDay, _previousWeek;

    private sealed record Slot(int SessionIndex, DateTimeOffset StartUtc, bool First, bool Last);

    public IctContextAggregator(IReadOnlyList<IctContextSession> sessions, IctCalendarBasis basis)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        if (sessions.Count == 0 || !Enum.IsDefined(basis)) throw new ArgumentException("Calendrier ICT absent.");
        _sessions = sessions.ToArray();
        _basis = basis;
        ValidateAndPrepare();
    }

    /// <summary>
    /// Déclare incomplets les seuls créneaux M5 attendus avant la reprise observée.
    /// Les pauses du calendrier restent exclues. Une reprise incohérente ne change aucun état.
    /// </summary>
    public void SkipIncompleteBefore(DateTimeOffset nextStartUtc, DateTimeOffset detectedAtUtc)
    {
        if (_next >= _slots.Count) throw new InvalidOperationException("Fin du calendrier ICT.");
        var resume = _next;
        while (resume < _slots.Count && _slots[resume].StartUtc < nextStartUtc) resume++;
        if (resume == _slots.Count || _slots[resume].StartUtc != nextStartUtc ||
            detectedAtUtc < nextStartUtc || detectedAtUtc < _lastDecision)
            throw new ArgumentException("Reprise ICT hors calendrier ou déclarée trop tôt.");

        while (_next < resume) SkipIncompleteFiveMinutes(_slots[_next].StartUtc, detectedAtUtc);
    }

    /// <summary>
    /// Déclare explicitement un créneau M5 incomplet à sa clôture ou plus tard.
    /// Les agrégats touchés ne pourront repartir qu'à leur prochain ancrage.
    /// Aucune bougie ni aucun prix ne sont déduits de la lacune.
    /// </summary>
    public void SkipIncompleteFiveMinutes(DateTimeOffset startUtc, DateTimeOffset detectedAtUtc)
    {
        if (_next >= _slots.Count) throw new InvalidOperationException("Fin du calendrier ICT.");
        var slot = _slots[_next];
        if (startUtc != slot.StartUtc || detectedAtUtc < slot.StartUtc.AddMinutes(5) ||
            detectedAtUtc < _lastDecision)
            throw new ArgumentException("Créneau ICT incomplet hors calendrier ou déclaré trop tôt.");

        _day = _week = _h4 = _midnight = null;
        Advance(slot, detectedAtUtc.ToUniversalTime());
    }

    /// <summary>Refuse les trous non prévus, les données futures et les changements d'instrument.</summary>
    public IctContextSnapshot? Observe(Candle bar, DateTimeOffset decisionTime)
    {
        ArgumentNullException.ThrowIfNull(bar);
        decisionTime = decisionTime.ToUniversalTime();
        if (_next >= _slots.Count) throw new InvalidOperationException("Fin du calendrier ICT.");
        var slot = _slots[_next];
        var session = _sessions[slot.SessionIndex];
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            (_instrument is not null && bar.Instrument != _instrument) ||
            bar.OpenTimeUtc != slot.StartUtc || bar.CloseTimeUtc != slot.StartUtc.AddMinutes(5) ||
            !bar.IsAvailableAt(decisionTime) || decisionTime < session.ScheduleKnownAtUtc ||
            (_lastDecision.HasValue && decisionTime < _lastDecision.Value))
            throw new ArgumentException("Bougie ICT manquante, indisponible ou hors calendrier.", nameof(bar));
        if (new[] { bar.Open, bar.High, bar.Low, bar.Close }.Any(price => price % 0.25m != 0))
            throw new ArgumentException("Prix ES hors tick.", nameof(bar));

        var local = TimeZoneInfo.ConvertTime(bar.OpenTimeUtc, _newYork).DateTime;
        var sessionAnchor = local.Date.AddHours(18);
        if (local < sessionAnchor) sessionAnchor = sessionAnchor.AddDays(-1);
        var h4Local = sessionAnchor.AddMinutes((int)(local - sessionAnchor).TotalMinutes / 240 * 240);
        var midnightLocal = local.Date;
        if (_newYork.IsInvalidTime(h4Local) || _newYork.IsAmbiguousTime(h4Local) ||
            _newYork.IsInvalidTime(midnightLocal) || _newYork.IsAmbiguousTime(midnightLocal))
            throw new InvalidOperationException("Ancrage ICT ambigu ou inexistant.");
        var h4Start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(h4Local, _newYork));
        var midnightStart = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(midnightLocal, _newYork));

        if (slot.First)
        {
            _day = null;
            if (session.StartsWeek) _week = null;
        }
        _day = Add(_day, bar, session.OpenUtc);
        _week = Add(_week, bar, session.StartsWeek && slot.First ? session.OpenUtc : null);
        _h4 = Add(_h4, bar, h4Start);
        _midnight = Add(_midnight, bar, midnightStart);
        _instrument = bar.Instrument;

        IctContextSnapshot? result = null;
        if (_previousDay is not null && _previousWeek is not null && _h4 is not null && _midnight is not null)
            result = new(bar, _h4.ToCandle(), _midnight.ToCandle(), _previousDay, _earlierDay, _previousWeek, _basis);

        Advance(slot, decisionTime);
        return result;
    }

    private void Advance(Slot slot, DateTimeOffset decisionTime)
    {
        _lastDecision = decisionTime;
        _next++;
        if (!slot.Last) return;

        // Une période incomplète remplace la référence antérieure par une absence explicite.
        // Le biais qui exige deux séances est refusé par IctEntry si EarlierDay est absent.
        _earlierDay = _previousDay;
        _previousDay = _day?.ToCandle();
        if (_sessions[slot.SessionIndex].EndsWeek) _previousWeek = _week?.ToCandle();
    }

    private static Aggregate? Add(Aggregate? current, Candle bar, DateTimeOffset? start)
    {
        if (start.HasValue && (current is null || current.Start != start.Value))
            current = bar.OpenTimeUtc == start.Value ? new Aggregate(bar) : null;
        else if (current is not null) current.Push(bar);
        return current;
    }

    private void ValidateAndPrepare()
    {
        static bool Aligned(DateTimeOffset value) => value.Offset == TimeSpan.Zero &&
            value.Ticks % TimeSpan.FromMinutes(5).Ticks == 0;
        static (int Year, int Week) Week(DateOnly date)
        {
            var value = date.ToDateTime(TimeOnly.MinValue);
            return (ISOWeek.GetYear(value), ISOWeek.GetWeekOfYear(value));
        }

        for (var index = 0; index < _sessions.Length; index++)
        {
            var session = _sessions[index] ?? throw new ArgumentException("Séance absente.");
            if (!Aligned(session.OpenUtc) || !Aligned(session.CloseUtc) || session.CloseUtc <= session.OpenUtc ||
                session.ScheduleKnownAtUtc.Offset != TimeSpan.Zero || session.ScheduleKnownAtUtc > session.OpenUtc ||
                session.Breaks is null || (index > 0 && (session.TradingDate <= _sessions[index - 1].TradingDate ||
                session.OpenUtc < _sessions[index - 1].CloseUtc)))
                throw new ArgumentException("Séance ICT invalide ou calendrier reçu trop tard.");
            var newWeek = index == 0 || Week(session.TradingDate) != Week(_sessions[index - 1].TradingDate);
            if (newWeek != session.StartsWeek || (newWeek && index > 0 && !_sessions[index - 1].EndsWeek) ||
                (!newWeek && _sessions[index - 1].EndsWeek))
                throw new ArgumentException("Semaine ICT partielle ou frontières incohérentes.");
            var prior = session.OpenUtc;
            foreach (var pause in session.Breaks)
            {
                if (pause is null || !Aligned(pause.StartUtc) || !Aligned(pause.EndUtc) ||
                    pause.StartUtc <= session.OpenUtc || pause.EndUtc >= session.CloseUtc ||
                    pause.StartUtc < prior || pause.EndUtc <= pause.StartUtc)
                    throw new ArgumentException("Pause ICT invalide.");
                prior = pause.EndUtc;
            }
            var starts = new List<DateTimeOffset>();
            for (var start = session.OpenUtc; start < session.CloseUtc; start = start.AddMinutes(5))
                if (!session.Breaks.Any(pause => start >= pause.StartUtc && start < pause.EndUtc)) starts.Add(start);
            if (starts.Count == 0) throw new ArgumentException("Séance ICT sans bougie attendue.");
            for (var i = 0; i < starts.Count; i++) _slots.Add(new(index, starts[i], i == 0, i == starts.Count - 1));
        }
    }

    private sealed class Aggregate(Candle first)
    {
        private readonly Instrument _instrument = first.Instrument;
        private readonly decimal _open = first.Open;
        private decimal _high = first.High, _low = first.Low, _close = first.Close;
        private long _volume = first.Volume;
        private DateTimeOffset _end = first.CloseTimeUtc, _available = first.AvailableAtUtc;
        public DateTimeOffset Start { get; } = first.OpenTimeUtc;

        public void Push(Candle bar)
        {
            _high = Math.Max(_high, bar.High);
            _low = Math.Min(_low, bar.Low);
            _close = bar.Close;
            _volume = checked(_volume + bar.Volume);
            _end = bar.CloseTimeUtc;
            _available = bar.AvailableAtUtc > _available ? bar.AvailableAtUtc : _available;
        }

        public Candle ToCandle() => new(_instrument, Start, _end, _available, _open, _high, _low, _close, _volume);
    }
}
