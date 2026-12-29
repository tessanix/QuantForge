namespace TradingBot.Core.Market;

public sealed record SessionSchedule(int RangeMinutes, TimeOnly CloseNewYork, IReadOnlyList<int> SecondsFromOpen);

public sealed record HistoryRow(DateOnly Date, string Symbol, decimal Open, decimal High, decimal Low,
    decimal Close, long Volume, long OpeningVolume, decimal[] Prices, decimal TickUsd);
