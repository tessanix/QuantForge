using QuantForge.Core.Strategies;

namespace QuantForge.Backtesting.Exploration;

public sealed record TrialKey(
    long Ordinal,
    string PreparationId,
    string EvaluationId,
    string TrialId);

public sealed record MeasurementWindow(
    DateTimeOffset WarmupStartUtc,
    DateTimeOffset StartUtc,
    DateTimeOffset EndExclusiveUtc);

public sealed record Trial<TParameters>(
    TrialKey Key,
    TParameters Parameters,
    MeasurementWindow Window,
    int? Seed);

public enum OutputDetail { Summary, Trades, Full }

public sealed record OutputRequest(bool IncludeSessions, bool IncludeTrace)
{
    public bool IncludeTrades { get; init; }

    public static OutputRequest For(OutputDetail detail, bool includeSessions = false) => detail switch
    {
        OutputDetail.Summary => new(includeSessions, false),
        OutputDetail.Trades => new(includeSessions, false) { IncludeTrades = true },
        OutputDetail.Full => new(includeSessions, true),
        _ => throw new ArgumentOutOfRangeException(nameof(detail))
    };
}

/// <summary>Transaction clôturée. Prix par action en USD ou en points d'indice. Net en USD, frais déjà déduits.</summary>
public sealed record TradeMeasure(
    string Instrument,
    int Quantity,
    decimal EntryPrice,
    decimal ExitPrice,
    decimal NetUsd,
    decimal? FeesUsd,
    DateOnly? SessionDate,
    DateTimeOffset? EntryAtUtc,
    DateTimeOffset? ExitAtUtc,
    string? Reason,
    string? ExpiryId,
    bool? IsLong);

public sealed class TrialBatch<TParameters>(
    string planId,
    string batchId,
    string preparationId,
    IReadOnlyList<Trial<TParameters>> trials
) {
    public string PlanId { get; } = planId;
    public string BatchId { get; } = batchId;
    public string PreparationId { get; } = preparationId;
    public IReadOnlyList<Trial<TParameters>> Trials { get; } = Array.AsReadOnly(trials.ToArray());
}

public interface IPreparedBacktest<TParameters, TReport> where TReport : class
{
    string PreparationId { get; }

    TrialResult<TReport> Run(
        Trial<TParameters> trial,
        OutputRequest output,
        CancellationToken cancellationToken);
}

public sealed record EquityParameters(
    OpeningRangeBreakoutSettings Strategy,
    BacktestOptions Execution,
    IntradayPlan? Plan);

public enum TrialStatus { Complete, Incomplete, Failed }
public enum DrawdownBasis { SessionClose, MinuteOpenAndClose }

public sealed record Exposure(
    int PendingOrders,
    int OpenPositions,
    int Reservations,
    decimal? ReservedRiskEur,
    decimal? ReservedRiskUsd);

public sealed record TrialStop(
    string Stage,
    string Reason,
    DateTimeOffset? AttemptedAtUtc,
    bool AttemptedAtIsEstimated,
    DateTimeOffset? LastProcessedUtc,
    Exposure? Remaining);

public sealed record SessionMeasure(
    DateOnly SessionDate,
    decimal OpeningEquityUsd,
    decimal ClosingEquityUsd,
    int Trades);

public sealed record TrialMetrics(
    int? Sessions,
    int Trades,
    decimal? NetUsd,
    decimal? FeesUsd,
    decimal? MaxDrawdownUsd,
    DrawdownBasis? DrawdownBasis,
    bool? DrawdownTriggered,
    int? ReadySlots,
    int? ScheduledSlots
) {
    public int? AmbiguousMinutes { get; init; }
}

public sealed record TrialResult<TReport>(
    TrialKey Key,
    TrialStatus Status,
    TrialMetrics? Metrics,
    TrialStop? Stop,
    IReadOnlyList<SessionMeasure>? Series,
    TReport? Trace
) where TReport : class {
    public IReadOnlyList<TradeMeasure>? Transactions { get; init; }
}
