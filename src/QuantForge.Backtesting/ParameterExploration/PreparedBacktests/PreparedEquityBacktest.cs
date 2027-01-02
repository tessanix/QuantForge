using QuantForge.Core;
using QuantForge.Core.Market;

namespace QuantForge.Backtesting.Exploration;

/// <summary>
/// Bloc ORB synthétique à horaires fixes. Seules les observations sont partagées.
/// Le moteur recrée pour chaque appel les historiques, le portefeuille et les limites de perte.
/// </summary>
public sealed class PreparedEquityBacktest : IPreparedBacktest<EquityParameters, BacktestReport>
{
    private readonly HistoryRow[] _rows;
    private readonly SessionSchedule _schedule;
    private readonly int _lookbackSessions;
    private readonly DateOnly[] _measuredDates;

    public string PreparationId { get; }
    public MeasurementWindow Window { get; }

    public PreparedEquityBacktest(
        string preparationId,
        IEnumerable<HistoryRow> source,
        SessionSchedule schedule,
        int lookbackSessions
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparationId);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(schedule.SecondsFromOpen);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lookbackSessions);
        PreparationId = preparationId;
        _schedule = schedule with { SecondsFromOpen = schedule.SecondsFromOpen.ToArray() };
        _lookbackSessions = lookbackSessions;
        _rows = source.Select(Freeze).ToArray();

        var dates = new List<DateOnly>();
        foreach (var row in _rows)
        {
            if (dates.Count > 0 && row.Date < dates[^1])
                throw new ArgumentException("Les séances doivent être chronologiques.", nameof(source));
            if (dates.Count == 0 || dates[^1] != row.Date) dates.Add(row.Date);
        }
        if (dates.Count <= lookbackSessions)
            throw new ArgumentException("Aucune séance à mesurer après amorçage.", nameof(source));
        _measuredDates = dates.Skip(lookbackSessions).ToArray();
        Window = new MeasurementWindow(
            new SessionClock(dates[0], schedule.CloseNewYork).OpenUtc,
            new SessionClock(_measuredDates[0], schedule.CloseNewYork).OpenUtc,
            new SessionClock(_measuredDates[^1], schedule.CloseNewYork).CloseUtc);
    }

    private static HistoryRow Freeze(HistoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(row.Prices);
        return row with
        {
            Prices = row.Prices.ToArray(),
            MinuteLows = row.MinuteLows?.ToArray(),
            Minutes = row.Minutes?.ToArray()
        };
    }

    public TrialResult<BacktestReport> Run(
        Trial<EquityParameters> trial,
        OutputRequest output,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(trial);
        ArgumentNullException.ThrowIfNull(output);
        if (trial.Key?.PreparationId != PreparationId || trial.Window != Window ||
            trial.Window.WarmupStartUtc.Offset != TimeSpan.Zero || trial.Window.StartUtc.Offset != TimeSpan.Zero ||
            trial.Window.EndExclusiveUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Bloc ou fenêtre de mesure incompatible avec la préparation ORB.", nameof(trial));

        var parameters = trial.Parameters;
        if (parameters is not { Strategy: not null, Execution: not null, Plan: null } || trial.Seed.HasValue ||
            parameters.Strategy.LookbackSessions != _lookbackSessions ||
            parameters.Strategy.OpeningMinutes != _schedule.RangeMinutes ||
            parameters.Execution.FirstSessionOfWeekOnly)
            throw new ArgumentException("Profil incompatible avec le rejeu ORB synthétique à horaires fixes.", nameof(trial));

        if (!output.IncludeTrace)
        {
            var reduction = new EquityReduction(output, _measuredDates, _lookbackSessions, parameters.Execution.InitialUsd);
            EquityBacktestEngine.Replay(parameters.Strategy, parameters.Execution, _rows, _schedule, null, reduction);
            cancellationToken.ThrowIfCancellationRequested();
            return reduction.Result(trial.Key);
        }

        // Le rapport natif reste le témoin indépendant des mesures accumulées en cours de rejeu.
        var report = EquityBacktestEngine.RunCore(parameters.Strategy, parameters.Execution, _rows, _schedule);
        cancellationToken.ThrowIfCancellationRequested();
        var metrics = report.Metrics;
        if (report.WarmupDays != _lookbackSessions || metrics.SessionCount != _measuredDates.Length ||
            !report.Sessions.Select(day => day.Date).SequenceEqual(_measuredDates) ||
            report.Sessions.Any(day => day.OpenRiskEur != 0) ||
            report.FinalUsd != parameters.Execution.InitialUsd + metrics.NetUsd)
            throw new InvalidDataException("Fenêtre, risque ou solde du rejeu ORB non rapproché.");

        var triggered = report.Sessions.Any(day => day.Events.Any(item =>
            item.Kind == "Suspended" && item.Detail == "DrawdownLimit"));
        var summary = new TrialMetrics(metrics.SessionCount, metrics.TradeCount, metrics.NetUsd,
            metrics.FeesUsd, metrics.MaxDrawdownUsd, DrawdownBasis.SessionClose, triggered, null, null);

        // Le cash non réglé reste inclus dans la valeur du compte. Le net comprend déjà les frais.
        var series = output.IncludeSessions
            ? report.Sessions.Select(day => new SessionMeasure(day.Date, day.InitialUsd,
                day.AvailableCashUsd + day.UnsettledUsd, day.Trades.Count)).ToArray()
            : null;
        return new(trial.Key, TrialStatus.Complete, summary, null, series, report);
    }
}

/// <summary>Une seule simulation. Les frais sont déjà déduits des sorties en USD.</summary>
internal sealed class EquityReduction(
    OutputRequest output,
    DateOnly[] dates,
    int warmup,
    decimal initialUsd
) {
    private readonly List<TradeMeasure>? _transactions = output.IncludeTrades ? [] : null;
    private readonly SessionMeasure[]? _series = output.IncludeSessions ? new SessionMeasure[dates.Length] : null;
    private int _sessions;
    private int _trades;
    private int _sessionTrades;
    private decimal _feesUsd;
    private decimal _netUsd;
    private decimal _peakUsd;
    private decimal _drawdownUsd;
    private bool _drawdownTriggered;

    public void RecordDrawdown() => _drawdownTriggered = true;

    public void RecordTrade(
        DateOnly date,
        ClosedTrade trade,
        DateTimeOffset entryAtUtc,
        DateTimeOffset exitAtUtc
    ) {
        _trades++;
        _sessionTrades++;
        _feesUsd += trade.FeesUsd;
        _transactions?.Add(new(trade.Symbol, trade.Shares, trade.EntryUsd, trade.ExitUsd, trade.NetUsd,
            trade.FeesUsd, date, entryAtUtc, exitAtUtc, trade.Reason, null, true));
    }

    public void EndSession(
        DateOnly date,
        decimal openingUsd,
        decimal closingUsd,
        decimal netUsd
    ) {
        if (_sessions >= dates.Length || dates[_sessions] != date || openingUsd + netUsd != closingUsd)
            throw new InvalidDataException("Séance ORB non rapprochée.");
        if (openingUsd <= 0m)
            throw new ArgumentException("Capital positif et séances chronologiques uniques requis.");
        _netUsd += netUsd;
        // Comme EquityPerformance.Calculate, échantillonner le drawdown à la clôture, même sans transaction.
        _peakUsd = Math.Max(_sessions == 0 ? initialUsd : _peakUsd, closingUsd);
        _drawdownUsd = Math.Max(_drawdownUsd, _peakUsd - closingUsd);
        if (_series is not null)
            _series[_sessions] = new(date, openingUsd, closingUsd, _sessionTrades);
        _sessionTrades = 0;
        _sessions++;
    }

    public void Finish(int totalDays, decimal finalUsd)
    {
        if (_sessions != dates.Length || totalDays - _sessions != warmup || initialUsd + _netUsd != finalUsd)
            throw new InvalidDataException("Fenêtre ou solde du rejeu ORB non rapproché.");
    }

    public TrialResult<BacktestReport> Result(TrialKey key)
    {
        var metrics = new TrialMetrics(_sessions, _trades, _netUsd, _feesUsd, _drawdownUsd,
            DrawdownBasis.SessionClose, _drawdownTriggered, null, null);
        return new(key, TrialStatus.Complete, metrics, null, _series, null) { Transactions = _transactions };
    }
}
