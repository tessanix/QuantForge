namespace QuantForge.Backtesting;

/// <summary>Contrat ES précis et intervalle de négociation en UTC, fin exclue.</summary>
public sealed record FuturesContractSegment(
    string ContractId,
    DateTimeOffset StartUtc,
    DateTimeOffset EndUtc,
    DateTimeOffset KnownAtUtc
);

/// <summary>
/// Calendrier fourni par une source externe. Ne fournit ni prix de changement ni ajustement.
/// Le raccordement n'autorise aucun engagement pendant une transition.
/// </summary>
public sealed class FuturesRollSchedule
{
    private readonly FuturesContractSegment[] _segments;
    private int _index;
    private DateTimeOffset? _previousEnd;

    public FuturesRollSchedule(IEnumerable<FuturesContractSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        _segments = segments.ToArray();
        if (_segments.Length == 0) throw new ArgumentException("Échéances manquantes.", nameof(segments));
        for (var i = 0; i < _segments.Length; i++)
        {
            var item = _segments[i] ?? throw new ArgumentException("Échéance absente.", nameof(segments));
            if (string.IsNullOrWhiteSpace(item.ContractId) ||
                item.StartUtc.Offset != TimeSpan.Zero || item.EndUtc.Offset != TimeSpan.Zero ||
                item.KnownAtUtc.Offset != TimeSpan.Zero || item.EndUtc <= item.StartUtc ||
                item.KnownAtUtc > item.StartUtc ||
                item.StartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
                item.EndUtc.Ticks % TimeSpan.TicksPerMinute != 0)
                throw new ArgumentException("Intervalle ou disponibilité de l'échéance invalide.", nameof(segments));
            if (i > 0 && (_segments[i - 1].EndUtc != item.StartUtc ||
                _segments[i - 1].ContractId == item.ContractId))
                throw new ArgumentException("Échéances discontinues ou répétées.", nameof(segments));
        }
    }

    /// <summary>
    /// Exige des minutes croissantes. Retourne vrai à un changement de contrat.
    /// Avant une transition, l'appelant doit annuler ou liquider ses engagements sur leur ancien contrat.
    /// </summary>
    public bool Advance(DateTimeOffset minuteStartUtc, bool hasCommitment)
    {
        if (minuteStartUtc.Offset != TimeSpan.Zero ||
            minuteStartUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            (_previousEnd.HasValue && minuteStartUtc < _previousEnd.Value))
            throw new ArgumentException("Minute non UTC, dupliquée ou hors ordre.", nameof(minuteStartUtc));
        var index = _index;
        while (index < _segments.Length && minuteStartUtc >= _segments[index].EndUtc) index++;
        if (index >= _segments.Length || minuteStartUtc < _segments[index].StartUtc)
            throw new ArgumentException("Minute hors des échéances documentées.", nameof(minuteStartUtc));
        if (_previousEnd.HasValue && index > _index + 1)
            throw new InvalidOperationException("Une échéance entière a été sautée.");
        var changed = _previousEnd.HasValue && index != _index;
        if (changed && hasCommitment)
            throw new InvalidOperationException("Engagement actif au changement d'échéance.");
        _index = index;
        _previousEnd = minuteStartUtc.AddMinutes(1);
        return changed;
    }

    public string ContractId => _segments[_index].ContractId;
}
