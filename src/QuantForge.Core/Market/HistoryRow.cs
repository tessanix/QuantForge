namespace QuantForge.Core.Market;

public sealed record SessionSchedule(int RangeMinutes, TimeOnly CloseNewYork, IReadOnlyList<int> SecondsFromOpen);

public sealed record HistoryRow(
    DateOnly Date,
    string Symbol,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume,
    long OpeningVolume,
    decimal[] Prices,
    decimal TickUsd
) {
    public HistoricalMinuteBar[]? Minutes { get; init; }
    public decimal[]? MinuteLows { get; init; }
    public DailyPrices? Daily { get; init; }
}

public sealed record DailyPrices(decimal High, decimal Low, decimal Close);
