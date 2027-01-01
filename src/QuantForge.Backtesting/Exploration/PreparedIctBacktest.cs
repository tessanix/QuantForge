using QuantForge.Core.Market;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting.Exploration;

public sealed record IctParameters(IctEntryParameters Entry, IctReplaySettings Execution)
{
    public void Validate() => IctReplayEngine.ValidateParameters(Execution, Entry);
}

/// <summary>
/// Un bloc ES mono-échéance et son calendrier hypothétique. La console contrôle la partition,
/// les statuts et les bornes avant de fournir les minutes. Aucun contexte mutable n'est partagé.
/// </summary>
public sealed class PreparedIctBacktest : IPreparedBacktest<IctParameters, IctReplayResult>
{
    private readonly Instrument _instrument;
    private readonly IctContextSession[] _sessions;
    private readonly string _expiryId;
    private readonly bool _allowMissingMinutes;
    private readonly List<Candle> _minutes = [];
    private readonly string? _readFailure;

    public string PreparationId { get; }
    public MeasurementWindow Window { get; }

    public PreparedIctBacktest(
        string preparationId,
        Instrument instrument,
        IEnumerable<Candle> source,
        IReadOnlyList<IctContextSession> sessions,
        string expiryId,
        bool allowMissingMinutes
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparationId);
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(expiryId);
        IctReplayEngine.ValidateSessions(sessions);
        PreparationId = preparationId;
        _instrument = instrument;
        _sessions = sessions.Select(s => s with { Breaks = s.Breaks.ToArray() }).ToArray();
        _expiryId = expiryId;
        _allowMissingMinutes = allowMissingMinutes;
        // La couverture du profil ICT inclut les créneaux d'amorçage.
        Window = new(_sessions[0].OpenUtc, _sessions[0].OpenUtc, _sessions[^1].CloseUtc);
        try
        {
            foreach (var minute in source) _minutes.Add(minute);
        }
        catch (Exception error) when (IctReplayEngine.IsReplayError(error))
        {
            // Le préchargement ne doit pas rendre une erreur de lecture visible avant son rang.
            _readFailure = error.Message;
        }
    }

    private IEnumerable<Candle> ReadMinutes()
    {
        foreach (var minute in _minutes) yield return minute;
        if (_readFailure is not null) throw new InvalidDataException(_readFailure);
    }

    public TrialResult<IctReplayResult> Run(
        Trial<IctParameters> trial,
        OutputRequest output,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(trial);
        ArgumentNullException.ThrowIfNull(output);
        if (trial.Key?.PreparationId != PreparationId || trial.Window != Window || trial.Seed.HasValue ||
            trial.Window.StartUtc.Offset != TimeSpan.Zero || trial.Window.WarmupStartUtc.Offset != TimeSpan.Zero ||
            trial.Window.EndExclusiveUtc.Offset != TimeSpan.Zero ||
            trial.Parameters?.Execution?.AllowMissingMinutes != _allowMissingMinutes)
            throw new ArgumentException("Bloc, calendrier ou profil ICT incompatible.", nameof(trial));

        var settings = trial.Parameters.Execution;
        var reduction = new IctReduction(_sessions, settings.InitialUsd, output);
        var engine = new IctReplayEngine(_instrument, settings, trial.Parameters.Entry, reduction);
        var stop = engine.ReplaySessions(ReadMinutes(), _sessions, _expiryId, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return engine.Result(trial.Key, stop);
    }
}

/// <summary>Mesures cumulées à réception des exécutions et des clôtures de séance.</summary>
internal sealed class IctReduction(IctContextSession[] sessions, decimal initialUsd, OutputRequest output)
{
    private readonly List<SessionMeasure>? _series = output.IncludeSessions ? [] : null;
    private readonly List<TradeMeasure>? _transactions = output.IncludeTrades ? [] : null;
    private IctFuturesBrokerEvent? _fill;
    private bool _isLong;
    private readonly decimal _initialUsd = initialUsd;
    private decimal _openingUsd = initialUsd;
    private decimal _netUsd, _feesUsd, _sessionNetUsd;
    private int _closed, _sessionTrades, _completed, _scheduled, _ready;
    private bool _reconciled = true;

    public bool IncludeTrace { get; } = output.IncludeTrace;
    public IReadOnlyList<SessionMeasure>? Series => _series?.AsReadOnly();
    public IReadOnlyList<TradeMeasure>? Transactions => _transactions?.AsReadOnly();

    public void Record(IctFuturesBrokerEvent item, bool isLong, string? expiryId)
    {
        if (item.Kind == "Filled")
        {
            _reconciled &= _fill is null;
            _fill = item;
            _isLong = isLong;
            return;
        }
        if (item.Kind != "Closed") return;
        if (_fill is not { Price: { } entry, Sizing: { Contract: not null } size } ||
            item.Price is not { } exit || item.NetUsd is not { } net)
        {
            _reconciled = false;
            return;
        }

        // Le prix de sortie inclut déjà le glissement. Le net comprend les frais aller-retour.
        _transactions?.Add(new(size.Contract, size.Quantity, entry, exit, net, size.RoundTripFeesUsd,
            sessions[_completed].TradingDate, _fill.AtUtc, item.AtUtc, item.Reason, expiryId, _isLong));
        _netUsd += net;
        _sessionNetUsd += net;
        _feesUsd += size.RoundTripFeesUsd;
        _closed++;
        _sessionTrades++;
        _fill = null;
    }

    public void CloseSession(
        DateOnly date,
        decimal equityUsd,
        int scheduled,
        int ready
    ) {
        _reconciled &= _completed < sessions.Length && date == sessions[_completed].TradingDate &&
            _fill is null && equityUsd == _openingUsd + _sessionNetUsd;
        _series?.Add(new(date, _openingUsd, equityUsd, _sessionTrades));
        _openingUsd = equityUsd;
        _sessionNetUsd = 0;
        _sessionTrades = 0;
        _completed++;
        _scheduled += scheduled;
        _ready += ready;
    }

    public TrialMetrics Measure(
        bool complete,
        IctFuturesBroker broker,
        decimal drawdownUsd,
        int scheduled,
        int ready
    ) {
        if (!_reconciled || complete && (_fill is not null || broker.HasPendingOrder || broker.HasOpenPosition ||
            broker.Account.Reservation is not null || _initialUsd + _netUsd != broker.Account.BalanceUsd ||
            _completed != sessions.Length || _scheduled != scheduled || _ready != ready))
            throw new InvalidDataException("Solde, engagements ou couverture ICT non rapprochés.");
        return new(_completed, _closed, complete ? _netUsd : null, complete ? _feesUsd : null,
            drawdownUsd, DrawdownBasis.MinuteOpenAndClose, broker.DrawdownTriggered, ready, scheduled);
    }
}
