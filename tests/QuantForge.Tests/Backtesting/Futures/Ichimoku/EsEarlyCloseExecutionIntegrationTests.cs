using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsEarlyCloseExecutionIntegrationTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _open = new(2023, 4, 6, 22, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _close = new(2023, 4, 7, 13, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _usualLiquidation = new(2023, 4, 7, 20, 40, 0, TimeSpan.Zero);

    private static (IchimokuFuturesBroker Broker, DateTimeOffset Liquidation) OpenLong()
    {
        var liquidation = EsEarlyCloseLiquidation.Select(_open, _close, _usualLiquidation, _open, []);
        Assert.Equal(_close.AddMinutes(-20), liquidation);
        var broker = new IchimokuFuturesBroker(5000, 1);
        var signal = new IchimokuSignal(true, 100, 99, 102, 1);
        var risk = new FuturesRiskInput(100, 99, true, 5000, 7.25m, 1, 4000, 400, 4, 1);
        var submittedAt = liquidation.AddMinutes(-1);
        var size = broker.Submit(signal, risk, submittedAt, liquidation, liquidation);
        Assert.Equal("MES", size.Contract);
        Assert.Equal(1, size.Quantity);
        Assert.Equal(1m, size.RoundTripFeesUsd);
        Assert.True(broker.HasPendingOrder);
        var entryBar = new Candle(_es, submittedAt, liquidation, liquidation, 100.25m, 100.5m, 100, 100.25m, 1);
        var fill = broker.Observe(entryBar, entryBar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Filled", fill!.Execution.Kind);
        Assert.Equal(100m, fill.FillPrice);
        Assert.True(broker.HasOpenPosition);
        Assert.False(broker.HasPendingOrder);
        return (broker, liquidation);
    }

    private static Candle AtLiquidation(
        DateTimeOffset liquidation,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) => new(_es, liquidation, liquidation.AddMinutes(1), liquidation.AddMinutes(1), open, high, low, close, 1);

    [Fact]
    public void ShortenedSessionLiquidatesAtBarAvailabilityAndAccountsForFeesAndSlippage()
    {
        var (broker, liquidation) = OpenLong();
        var bar = AtLiquidation(liquidation, 100.25m, 100.5m, 100, 100.5m);
        var result = broker.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Closed", result!.Execution.Kind);
        Assert.Equal("SessionEnd", result.Execution.Reason);
        Assert.Equal(100.5m, result.Execution.Price);
        Assert.Equal(100.25m, result.FillPrice);
        Assert.Equal(0.25m, result.NetUsd);
        Assert.Equal(5000.25m, broker.Account.BalanceUsd);
        Assert.Equal(_close.AddMinutes(-19), result.Execution.AtUtc);
        Assert.Null(broker.Account.Reservation);
        Assert.False(broker.HasOpenPosition);
    }

    [Fact]
    public void StopTouchedInLiquidationMinuteTakesPriorityWithoutAmbiguity()
    {
        var (broker, liquidation) = OpenLong();
        var bar = AtLiquidation(liquidation, 100.25m, 100.5m, 99, 99.5m);
        var result = broker.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Stop", result!.Execution.Reason);
        Assert.Equal(99m, result.Execution.Price);
        Assert.Equal(98.75m, result.FillPrice);
        Assert.Equal(-7.25m, result.NetUsd);
        Assert.Equal(4992.75m, broker.Account.BalanceUsd);
        Assert.Equal(_close.AddMinutes(-19), result.Execution.AtUtc);
        Assert.Equal(0, broker.AmbiguousMinutes);
        Assert.Null(broker.Account.Reservation);
    }

    [Fact]
    public void TargetTouchedInLiquidationMinuteTakesPriorityWithoutAmbiguity()
    {
        var (broker, liquidation) = OpenLong();
        var bar = AtLiquidation(liquidation, 100.25m, 102, 100, 101.5m);
        var result = broker.Observe(bar, bar.AvailableAtUtc, 100, 100, null);
        Assert.Equal("Target", result!.Execution.Reason);
        Assert.Equal(102m, result.Execution.Price);
        Assert.Equal(101.75m, result.FillPrice);
        Assert.Equal(7.75m, result.NetUsd);
        Assert.Equal(5007.75m, broker.Account.BalanceUsd);
        Assert.Equal(_close.AddMinutes(-19), result.Execution.AtUtc);
        Assert.Equal(0, broker.AmbiguousMinutes);
        Assert.Null(broker.Account.Reservation);
    }

    [Fact]
    public void BothProtectiveLevelsInLiquidationMinuteRemainAmbiguousInStrictMode()
    {
        var (broker, liquidation) = OpenLong();
        var bar = AtLiquidation(liquidation, 100.25m, 102, 99, 100.5m);
        Assert.Throws<InvalidOperationException>(() => broker.Observe(bar, bar.AvailableAtUtc, 100, 100, null));
        Assert.True(broker.HasOpenPosition);
        Assert.NotNull(broker.Account.Reservation);
        Assert.Equal(5000m, broker.Account.BalanceUsd);
    }
}
