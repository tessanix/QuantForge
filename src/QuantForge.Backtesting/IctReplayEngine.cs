using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting;

/// <summary>Hypothèses futures en USD et points ES ; le calendrier est fourni séparément.</summary>
public sealed record IctReplaySettings(
    decimal InitialUsd,
    decimal RiskBudgetUsd,
    decimal EsMarginUsd,
    decimal MesMarginUsd,
    decimal EsRoundTripFeeUsd,
    decimal MesRoundTripFeeUsd,
    int ExitSlippageTicks,
    IctRiskLimits RiskLimits
);

/// <summary>Minute ES complète ; les références de contexte proviennent du calendrier appelant.</summary>
public sealed record IctReplayFrame(
    Candle Bar,
    DateOnly SessionDate,
    DateTimeOffset LiquidationTimeUtc,
    IctEntryInputs? Context = null,
    bool ScheduledBreakBefore = false,
    string? ExpiryId = null,
    bool? HighBeforeLow = null
) {
    public Func<Candle, IctEntryInputs?>? ContextFactory { get; init; }
}

public sealed record IctReplayDecision(DateTimeOffset AtUtc, IctEntrySignal? Signal, string? Refusal);
public sealed record IctReplaySession(DateOnly SessionDate, decimal BalanceUsd, decimal EquityUsd);
public sealed record IctReplayResult(
    bool Complete,
    decimal BalanceUsd,
    decimal MaxDrawdownUsd,
    decimal MaxDrawdownFraction,
    bool HasPendingOrder,
    bool HasOpenPosition,
    decimal ReservedRiskUsd,
    IReadOnlyList<IctFuturesBrokerEvent> Events,
    IReadOnlyList<IctRiskEvent> RiskEvents,
    IReadOnlyList<IctReplayDecision> Decisions,
    IReadOnlyList<IctReplaySession> Sessions
);

/// <summary>
/// Orchestration stricte de minutes et de contextes pré-calculés. L'appelant atteste les
/// séances, pauses, références et échéances. Une erreur interrompt le rejeu sans effacer
/// les engagements ; seul Finish peut qualifier un rapport complet.
/// </summary>
public sealed class IctReplayEngine
{
    private static readonly TimeZoneInfo _newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private readonly IctReplaySettings _settings;
    private readonly IctFuturesBroker _broker;
    private readonly IctFiveMinuteAtr _atr = new();
    private readonly Queue<Candle> _window = new();
    private readonly HashSet<(DateOnly Date, int Window)> _used = [];
    private readonly List<IctFuturesBrokerEvent> _events = [];
    private readonly List<IctReplayDecision> _decisions = [];
    private readonly List<IctReplaySession> _sessions = [];
    private IctFiveMinuteAggregator _aggregator = new();
    private Candle? _lastBar;
    private DateOnly? _session;
    private DateTimeOffset? _liquidation;
    private string? _expiry;
    private (DateOnly Date, int Window)? _pendingWindow;
    private DateTimeOffset? _pendingDecision;
    private bool _afterBreak;
    private bool _halted;
    private bool _finished;
    private decimal _peak;
    private decimal _maxDrawdown;
    private decimal _maxDrawdownFraction;

    public IctReplayEngine(Instrument instrument, IctReplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.RiskLimits);
        if (settings.RiskBudgetUsd <= 0 || settings.EsMarginUsd <= 0 || settings.MesMarginUsd <= 0 ||
            settings.EsRoundTripFeeUsd < 0 || settings.MesRoundTripFeeUsd < 0 || settings.ExitSlippageTicks < 0)
            throw new ArgumentException("Hypothèses futures invalides.", nameof(settings));
        _settings = settings;
        _broker = new IctFuturesBroker(instrument, settings.InitialUsd, settings.ExitSlippageTicks, settings.RiskLimits);
        _peak = settings.InitialUsd;
    }

    /// <summary>
    /// L'ouverture est supposée observable au début de la minute ; la bougie est reçue
    /// exactement à sa clôture. Les ambiguïtés d'exécution ne sont jamais résolues implicitement.
    /// </summary>
    public void Observe(IctReplayFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (_halted || _finished) throw new InvalidOperationException("Rejeu déjà arrêté.");
        try { Process(frame); }
        catch { _halted = true; throw; }
    }

    private void Process(IctReplayFrame frame)
    {
        var bar = frame.Bar ?? throw new ArgumentException("Minute absente.");
        if (frame.Context is not null && frame.ContextFactory is not null)
            throw new ArgumentException("Un seul fournisseur de contexte ICT est permis.");
        if (bar.Instrument.Symbol != "ES" || bar.Instrument.TickSize != 0.25m ||
            bar.OpenTimeUtc.Ticks % TimeSpan.TicksPerMinute != 0 ||
            bar.CloseTimeUtc != bar.OpenTimeUtc.AddMinutes(1) ||
            frame.LiquidationTimeUtc.UtcTicks % TimeSpan.TicksPerMinute != 0 || bar.Open % 0.25m != 0)
            throw new ArgumentException("Minute, disponibilité ou liquidation ICT invalide.");
        if (_lastBar is not null)
        {
            if (bar.OpenTimeUtc < _lastBar.CloseTimeUtc || bar.Instrument != _lastBar.Instrument ||
                !string.Equals(frame.ExpiryId, _expiry, StringComparison.Ordinal))
                throw new ArgumentException("Chronologie, instrument ou échéance ICT incompatible.");
            if (bar.OpenTimeUtc != _lastBar.CloseTimeUtc)
            {
                if (!frame.ScheduledBreakBefore || _broker.HasOpenPosition || _broker.HasPendingOrder)
                    throw new InvalidOperationException("Lacune ou pause avec engagement ICT.");
                _aggregator = new IctFiveMinuteAggregator();
                _window.Clear();
                _afterBreak = true;
            }
        }
        else _expiry = frame.ExpiryId;

        if (_session == frame.SessionDate && _liquidation != frame.LiquidationTimeUtc.ToUniversalTime())
            throw new ArgumentException("Liquidation ICT incohérente dans la séance.");
        if (_session != frame.SessionDate)
        {
            if (_session is { } previous)
            {
                if (frame.SessionDate <= previous || _broker.HasOpenPosition || _broker.HasPendingOrder)
                    throw new InvalidOperationException("Changement de séance ICT incompatible avec un engagement.");
                AddSession(previous);
            }
            _broker.BeginSession(frame.SessionDate, bar.OpenTimeUtc);
            _session = frame.SessionDate;
            _liquidation = frame.LiquidationTimeUtc.ToUniversalTime();
        }

        // À la frontière partagée, l'ouverture n'est pas prouvée postérieure à la décision.
        var opened = _broker.HasPendingOrder && _pendingDecision == bar.OpenTimeUtc
            ? null : _broker.ObserveOpen(bar.OpenTimeUtc, bar.Open);
        Record(opened);
        if (opened?.Kind == "Filled")
        {
            if (_pendingWindow is null) throw new InvalidOperationException("Fenêtre de l'ordre absente.");
            _used.Add(_pendingWindow.Value);
            _pendingWindow = null;
            _pendingDecision = null;
        }
        else if (opened?.Kind is "Expired" or "Rejected")
        {
            _pendingWindow = null;
            _pendingDecision = null;
        }
        Mark(bar.Open);

        // Les extrêmes et la clôture ne deviennent disponibles qu'en fin de minute.
        if (bar.AvailableAtUtc != bar.CloseTimeUtc ||
            new[] { bar.High, bar.Low, bar.Close }.Any(p => p % 0.25m != 0))
            throw new ArgumentException("Prix de minute ES hors tick.");
        if (_broker.HasOpenPosition)
            Record(_broker.ObserveMinute(bar, bar.CloseTimeUtc, frame.HighBeforeLow));
        if (!_broker.HasPendingOrder) { _pendingWindow = null; _pendingDecision = null; }
        Mark(bar.Close);

        var m5 = _aggregator.Observe(bar, bar.CloseTimeUtc);
        if (m5 is not null)
        {
            var atr = _atr.Observe(m5, bar.CloseTimeUtc, _afterBreak);
            _afterBreak = false;
            _window.Enqueue(m5);
            if (_window.Count > 21) _window.Dequeue();
            // Le contexte M5 n'est demandé qu'après l'ouverture et réception de la minute.
            var suppliedContext = frame.ContextFactory is null ? frame.Context : frame.ContextFactory(m5);
            if (suppliedContext is { } context)
            {
                if (context.CurrentM5 != m5) throw new ArgumentException("Contexte M5 différent des minutes reçues.");
                if (atr.HasValue && _window.Count == 21)
                    Evaluate(context, atr.Value, frame.LiquidationTimeUtc);
            }
            else if (atr.HasValue && _window.Count == 21)
            {
                var local = TimeZoneInfo.ConvertTime(m5.OpenTimeUtc, _newYork);
                if (local.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) &&
                    local.TimeOfDay >= TimeSpan.FromHours(10) && local.TimeOfDay <= TimeSpan.FromHours(16))
                    _decisions.Add(new IctReplayDecision(m5.AvailableAtUtc, null, "ContextUnavailable"));
            }
        }
        else if (frame.Context is not null) throw new ArgumentException("Contexte sans clôture M5.");
        _lastBar = bar;
    }

    private void Evaluate(IctEntryInputs context, decimal atr, DateTimeOffset liquidation)
    {
        var m5 = context.CurrentM5;
        var local = TimeZoneInfo.ConvertTime(m5.OpenTimeUtc, _newYork);
        var date = DateOnly.FromDateTime(local.DateTime);
        var window = local.TimeOfDay < TimeSpan.FromHours(14) ? 1 : 2;
        var trend = IctSwingTrend.Evaluate(_window.ToArray(), m5.AvailableAtUtc)
            ?? throw new InvalidOperationException("Tendance ICT indisponible.");
        var input = context with
        {
            AtrPoints = atr,
            AtrAvailableAtUtc = m5.AvailableAtUtc,
            SwingTrend = trend,
            SwingTrendAvailableAtUtc = m5.AvailableAtUtc,
            PositionOpen = _broker.HasOpenPosition || _broker.HasPendingOrder,
            WindowAlreadyUsed = _used.Contains((date, window))
        };
        var decision = IctEntry.Evaluate(input, new IctEntryParameters(), m5.AvailableAtUtc);
        _decisions.Add(new IctReplayDecision(m5.AvailableAtUtc, decision.Signal, decision.Refusal));
        if (decision.Signal is not { } signal) return;
        if (m5.AvailableAtUtc >= liquidation)
        {
            _decisions.Add(new IctReplayDecision(m5.AvailableAtUtc, null, "PastLiquidation"));
            return;
        }
        var isLong = signal.Side == IctEntrySide.Long;
        var stop = m5.Close + (isLong ? -signal.RiskPoints : signal.RiskPoints);
        if (stop <= 0 || signal.RewardRatio is not (1m or 3m))
        {
            _decisions.Add(new IctReplayDecision(m5.AvailableAtUtc, null, "InvalidRisk"));
            return;
        }
        var risk = new FuturesRiskInput(m5.Close, stop, isLong, Math.Max(0, _broker.Account.AvailableUsd),
            _settings.RiskBudgetUsd, _settings.ExitSlippageTicks, _settings.EsMarginUsd, _settings.MesMarginUsd,
            _settings.EsRoundTripFeeUsd, _settings.MesRoundTripFeeUsd);
        var order = new IctFuturesOrder(risk, (int)signal.RewardRatio, m5.AvailableAtUtc,
            m5.AvailableAtUtc.AddMinutes(5), liquidation);
        var refusal = _broker.Submit(order);
        if (refusal is not null) _decisions.Add(new IctReplayDecision(m5.AvailableAtUtc, null, refusal));
        else { _pendingWindow = (date, window); _pendingDecision = m5.AvailableAtUtc; }
    }

    private void Record(IctFuturesBrokerEvent? item)
    {
        if (item is not null) _events.Add(item);
    }

    private void Mark(decimal price)
    {
        var equity = _broker.ProjectedEquityUsd(price);
        _peak = Math.Max(_peak, equity);
        var drawdown = _peak - equity;
        _maxDrawdown = Math.Max(_maxDrawdown, drawdown);
        _maxDrawdownFraction = Math.Max(_maxDrawdownFraction, drawdown / _peak);
    }

    private void AddSession(DateOnly date)
    {
        if (_lastBar is null) throw new InvalidOperationException("Séance sans observation.");
        _sessions.Add(new IctReplaySession(date, _broker.Account.BalanceUsd,
            _broker.ProjectedEquityUsd(_lastBar.Close)));
    }

    public IctReplayResult Snapshot() => new(false, _broker.Account.BalanceUsd, _maxDrawdown,
        _maxDrawdownFraction, _broker.HasPendingOrder, _broker.HasOpenPosition, _broker.Account.ReservedRiskUsd,
        _events.ToArray(), _broker.RiskEvents.ToArray(), _decisions.ToArray(), _sessions.ToArray());

    /// <summary>La borne exclusive du calendrier est exigée pour qualifier le résultat complet.</summary>
    public IctReplayResult Finish(DateTimeOffset expectedEndUtc)
    {
        if (_halted || _finished || _lastBar is null || _session is null ||
            expectedEndUtc.ToUniversalTime() != _lastBar.CloseTimeUtc ||
            _broker.HasPendingOrder || _broker.HasOpenPosition)
            throw new InvalidOperationException("Rejeu ICT incomplet ou engagement actif.");
        AddSession(_session.Value);
        _finished = true;
        return Snapshot() with { Complete = true };
    }
}
