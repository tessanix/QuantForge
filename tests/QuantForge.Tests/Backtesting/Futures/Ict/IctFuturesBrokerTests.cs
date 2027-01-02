using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctFuturesBrokerTests
{
    private static readonly Instrument _instrument = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _decision = new(2023, 5, 1, 14, 0, 0, TimeSpan.Zero);
    private static readonly FuturesRiskInput _risk = new(100, 95, true, 2200, 30, 1, 10000, 1000, 4, 1);

    private static IctFuturesOrder Order(FuturesRiskInput? risk = null) => new(
        risk ?? _risk, 1, _decision, _decision.AddMinutes(5), _decision.AddMinutes(10));

    private static Candle Bar(
        int offset,
        decimal open,
        decimal high,
        decimal low,
        decimal close
    ) {
        var start = _decision.AddMinutes(offset);
        return new Candle(_instrument, start, start.AddMinutes(1), start.AddMinutes(1),
            open, high, low, close, 10);
    }

    [Fact]
    public void RiskMonitorRequiresSessionAndDrawdownOnLocksWithoutBlockingExit()
    {
        var limits = new IctRiskLimits(1000, 1000, 0.001m);
        var broker = new IctFuturesBroker(_instrument, 2200, 1, limits);
        Assert.Throws<InvalidOperationException>(() => broker.Submit(Order()));
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Equal(2197.75m, broker.ProjectedEquityUsd(101));
        Assert.Equal("DrawdownLimit", broker.RiskBlockReason);
        Assert.Equal(2197.75m, broker.RiskEvents.Last().ProjectedEquityUsd);
        Assert.True(broker.HasOpenPosition);
        var exit = broker.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(2));
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal("DrawdownLimit", broker.RiskBlockReason);
        var next = _decision.AddDays(1);
        broker.BeginSession(new DateOnly(2023, 5, 2), next);
        Assert.Equal("DrawdownLimit", broker.RiskBlockReason);
        Assert.Equal("Suspended", broker.Submit(Order() with
        {
            DecisionTimeUtc = next, ExpiryTimeUtc = next.AddMinutes(5), LiquidationTimeUtc = next.AddMinutes(10)
        }));
    }

    [Fact]
    public void DisabledDrawdownStillEnforcesDailyLimitAndReleasesNextSession()
    {
        var limits = new IctRiskLimits(2, 1000, 0.001m, DrawdownLimitEnabled: false);
        var broker = new IctFuturesBroker(_instrument, 2200, 1, limits);
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Equal("DailyLossLimit", broker.RiskBlockReason);
        Assert.Equal("Target", broker.ObserveMinute(Bar(1, 101, 106, 100, 105), _decision.AddMinutes(2))!.Reason);
        Assert.Equal("DailyLossLimit", broker.RiskBlockReason);
        var next = _decision.AddDays(1);
        broker.BeginSession(new DateOnly(2023, 5, 2), next);
        Assert.Null(broker.RiskBlockReason);
        Assert.Null(broker.Submit(Order() with
        {
            DecisionTimeUtc = next, ExpiryTimeUtc = next.AddMinutes(5), LiquidationTimeUtc = next.AddMinutes(10)
        }));
    }

    [Fact]
    public void DisabledDrawdownDoesNotLockWhenDailyAndWeeklyBudgetsRemain()
    {
        var limits = new IctRiskLimits(1000, 1000, 0.001m, DrawdownLimitEnabled: false);
        var broker = new IctFuturesBroker(_instrument, 2200, 1, limits);
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Equal(2197.75m, broker.ProjectedEquityUsd(101));
        Assert.Null(broker.RiskBlockReason);
        Assert.False(broker.Suspended);
    }

    [Fact]
    public void DisabledDrawdownAloneDoesNotRemoveWeeklyLock()
    {
        var limits = new IctRiskLimits(1000, 2, 0.001m, DrawdownLimitEnabled: false);
        var broker = new IctFuturesBroker(_instrument, 2200, 1, limits);
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Equal("WeeklyLossLimit", broker.RiskBlockReason);
        Assert.Equal("Target", broker.ObserveMinute(Bar(1, 101, 106, 100, 105), _decision.AddMinutes(2))!.Reason);
        broker.BeginSession(new DateOnly(2023, 5, 2), _decision.AddDays(1));
        Assert.Equal("WeeklyLossLimit", broker.RiskBlockReason);
        broker.BeginSession(new DateOnly(2023, 5, 8), _decision.AddDays(7));
        Assert.Null(broker.RiskBlockReason);
    }

    [Fact]
    public void SessionChangeCannotDiscardOrderOrPositionAndManualSuspensionStaysDistinct()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1, new IctRiskLimits(1000, 1000, 0.5m));
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Throws<ArgumentException>(() => broker.BeginSession(new DateOnly(2023, 5, 2), _decision.AddDays(1)));
        Assert.True(broker.HasPendingOrder);
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Throws<ArgumentException>(() => broker.BeginSession(new DateOnly(2023, 5, 2), _decision.AddDays(1), 101));
        Assert.True(broker.HasOpenPosition);
        broker.Suspend();
        Assert.Null(broker.RiskBlockReason);
        Assert.True(broker.Suspended);
        Assert.Equal("Stop", broker.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(2))!.Reason);
        broker.BeginSession(new DateOnly(2023, 5, 2), _decision.AddDays(1));
        Assert.True(broker.Suspended);
    }

    [Fact]
    public void RiskMonitorRejectsFutureBarBeforeReadingItsLowForSlippage()
    {
        var limits = new IctRiskLimits(1000, 1000, 0.5m, DrawdownLimitEnabled: false);
        var broker = new IctFuturesBroker(_instrument, 2200, 401, limits);
        var risk = _risk with { ExitSlippageTicks = 401, AvailableRiskUsd = 1000 };
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order(risk)));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var count = broker.RiskEvents.Count;
        Assert.Throws<ArgumentException>(() =>
            broker.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(1)));
        Assert.Equal(count, broker.RiskEvents.Count);
        Assert.True(broker.HasOpenPosition);
    }

    [Fact]
    public void FillsAfterDecisionReservesMesAndAccountsForStopFeesAndSlippage()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Throws<ArgumentException>(() => broker.ObserveOpen(_decision, 100));
        Assert.True(broker.HasPendingOrder);
        var entry = broker.ObserveOpen(_decision.AddMinutes(1), 101);
        Assert.Equal("Filled", entry!.Kind);
        Assert.Equal("MES", entry.Sizing!.Contract);
        Assert.Equal(1, entry.Sizing.Quantity);
        Assert.Equal(1199, broker.Account.AvailableUsd);
        Assert.Equal(27.25m, broker.Account.ReservedRiskUsd);
        var exit = broker.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(2));
        Assert.Equal("Closed", exit!.Kind);
        Assert.Equal("Stop", exit.Reason);
        Assert.Equal(95.75m, exit.Price);
        Assert.Equal(-27.25m, exit.NetUsd);
        Assert.Equal(2172.75m, broker.Account.BalanceUsd);
        Assert.Equal(0m, broker.Account.ReservedRiskUsd);
        Assert.False(broker.HasOpenPosition);
    }

    [Fact]
    public void ProtectionChangeIsAuditableAndDoesNotMutateBalance()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var adjusted = broker.ObserveMinute(Bar(1, 101, 104.75m, 100, 103), _decision.AddMinutes(2));
        Assert.Equal("StopAdjusted", adjusted!.Kind);
        Assert.Equal("EffectiveNextOpen", adjusted.Reason);
        Assert.Equal(_decision.AddMinutes(2), adjusted.AtUtc);
        Assert.Equal(102, adjusted.Price);
        Assert.Equal(102, broker.ActiveStop);
        Assert.Equal(2200, broker.Account.BalanceUsd);
        Assert.Equal(27.25m, broker.Account.ReservedRiskUsd);
        var exit = broker.ObserveOpen(_decision.AddMinutes(2), 101.75m);
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal(101.50m, exit.Price);
        Assert.Equal(1.50m, exit.NetUsd);
    }
    [Fact]
    public void TargetIncludesFeesAndAdverseExitSlippage()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var exit = broker.ObserveMinute(Bar(1, 101, 106, 100, 105), _decision.AddMinutes(2));
        Assert.Equal("Target", exit!.Reason);
        Assert.Equal(105.75m, exit.Price);
        Assert.Equal(22.75m, exit.NetUsd);
        Assert.Equal(2222.75m, broker.Account.BalanceUsd);
    }

    [Fact]
    public void SuspensionCancelsPendingAndDoesNotPreventProtectionExit()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        broker.Suspend();
        Assert.False(broker.HasPendingOrder);
        Assert.Equal("Suspended", broker.Submit(Order()));

        var active = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(active.Submit(Order()));
        Assert.Equal("Filled", active.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        active.Suspend();
        var exit = active.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(2));
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal(2172.75m, active.Account.BalanceUsd);
    }

    [Fact]
    public void RejectsInsufficientRiskWithoutFeesOrReservation()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order(_risk with { AvailableRiskUsd = 1 })));
        var entry = broker.ObserveOpen(_decision.AddMinutes(1), 101);
        Assert.Equal("Rejected", entry!.Kind);
        Assert.Equal("InsufficientRiskBudget", entry.Reason);
        Assert.Equal(2200, broker.Account.BalanceUsd);
        Assert.Null(broker.Account.Reservation);
        Assert.False(broker.HasOpenPosition);
    }

    [Fact]
    public void OrderExpiresBeforeEntryWithoutFees()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        var entry = broker.ObserveOpen(_decision.AddMinutes(5), 101);
        Assert.Equal("Expired", entry!.Kind);
        Assert.Equal(2200, broker.Account.BalanceUsd);
        Assert.Null(broker.Account.Reservation);
    }

    [Fact]
    public void MissingMinuteCancelsPendingEntryWithoutChargingOrSuspending()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        var resume = _decision.AddMinutes(3);
        Assert.Throws<ArgumentException>(() => broker.HandleGap(_decision.AddMinutes(-1)));
        Assert.Throws<ArgumentException>(() => broker.HandleGap(resume.AddSeconds(1)));
        Assert.True(broker.HasPendingOrder);
        var cancelled = broker.HandleGap(resume);
        Assert.Equal("Cancelled", cancelled!.Kind);
        Assert.Equal("MissingMinute", cancelled.Reason);
        Assert.Equal(resume, cancelled.AtUtc);
        Assert.Null(cancelled.Price);
        Assert.Null(broker.ObserveOpen(resume, 101));
        Assert.False(broker.HasPendingOrder);
        Assert.False(broker.HasOpenPosition);
        Assert.False(broker.Suspended);
        Assert.Null(broker.Account.Reservation);
        Assert.Equal(2200m, broker.Account.AvailableUsd);
    }

    [Theory]
    [InlineData(true, 94, "Stop", 93.75, -32.25)]
    [InlineData(false, 106, "Stop", 106.25, -32.25)]
    [InlineData(true, 106, "Target", 105.75, 27.75)]
    [InlineData(false, 94, "Target", 94.25, 27.75)]
    public void GapPreservesProtectionAndUsesFirstObservedOpenEvenDuringSuspension(
        bool isLong,
        decimal open,
        string reason,
        decimal fill,
        decimal netUsd
    ) {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order(_risk with { IsLong = isLong, StopPrice = isLong ? 95 : 105 })));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 100)!.Kind);
        Assert.Null(broker.ObserveMinute(Bar(1, 100, 101, 99, 100), _decision.AddMinutes(2)));
        broker.Suspend();
        var resume = _decision.AddMinutes(5);
        Assert.Throws<ArgumentException>(() => broker.ObserveOpen(resume, open));
        Assert.Null(broker.HandleGap(resume));
        Assert.True(broker.HasOpenPosition);
        Assert.True(broker.Suspended);
        Assert.Equal(27.25m, broker.Account.ReservedRiskUsd);
        Assert.Equal(2200m, broker.Account.BalanceUsd);
        var exit = broker.ObserveOpen(resume, open);
        Assert.Equal(reason, exit!.Reason);
        Assert.Equal(resume, exit.AtUtc);
        Assert.Equal(fill, exit.Price);
        Assert.Equal(netUsd, exit.NetUsd);
        Assert.Null(broker.Account.Reservation);
        Assert.True(broker.Suspended);
    }

    [Fact]
    public void GapPreservesAdjustedStopAndRiskLock()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1, new IctRiskLimits(1000, 1000, 0.001m));
        broker.BeginSession(new DateOnly(2023, 5, 1), _decision);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 100)!.Kind);
        Assert.Throws<ArgumentException>(() => broker.HandleGap(_decision.AddMinutes(4)));
        Assert.Equal("StopAdjusted", broker.ObserveMinute(Bar(1, 100, 104, 99, 102), _decision.AddMinutes(2))!.Kind);
        var resume = _decision.AddMinutes(4);
        Assert.Null(broker.HandleGap(resume));
        Assert.Equal(101m, broker.ActiveStop);
        Assert.Equal("DrawdownLimit", broker.RiskBlockReason);
        Assert.Equal("Stop", broker.ObserveOpen(resume, 100)!.Reason);
        Assert.Equal("DrawdownLimit", broker.RiskBlockReason);
    }

    [Fact]
    public void GapCannotSkipScheduledLiquidationOrReleasePosition()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 100)!.Kind);
        Assert.Null(broker.ObserveMinute(Bar(1, 100, 101, 99, 100), _decision.AddMinutes(2)));
        var liquidation = Order().LiquidationTimeUtc;
        Assert.Throws<InvalidOperationException>(() => broker.HandleGap(liquidation.AddMinutes(1)));
        Assert.True(broker.HasOpenPosition);
        Assert.Equal(27.25m, broker.Account.ReservedRiskUsd);
        Assert.Null(broker.HandleGap(liquidation));
        Assert.Equal("SessionEnd", broker.ObserveOpen(liquidation, 100)!.Reason);
    }

    [Fact]
    public void ShortGapUsesObservedOpenAndAccruesLossBeyondStop()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order(_risk with { IsLong = false, StopPrice = 105 })));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        Assert.Null(broker.ObserveMinute(Bar(1, 101, 102, 100, 101), _decision.AddMinutes(2)));
        var exit = broker.ObserveOpen(_decision.AddMinutes(2), 107);
        Assert.Equal("Stop", exit!.Reason);
        Assert.Equal(107.25m, exit.Price);
        Assert.Equal(-32.25m, exit.NetUsd);
    }

    [Fact]
    public void InvalidSlippagePriceRejectsBeforeMutatingPositionOrAccount()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 401);
        var risk = _risk with { ExitSlippageTicks = 401, AvailableRiskUsd = 1000 };
        Assert.Null(broker.Submit(Order(risk)));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var before = broker.Account.ReservedRiskUsd;
        Assert.Throws<InvalidOperationException>(() =>
            broker.ObserveMinute(Bar(1, 101, 101, 96, 97), _decision.AddMinutes(2)));
        Assert.True(broker.HasOpenPosition);
        Assert.Equal(before, broker.Account.ReservedRiskUsd);
        Assert.Equal(2200, broker.Account.BalanceUsd);
        var target = broker.ObserveMinute(Bar(1, 101, 106, 100.5m, 105), _decision.AddMinutes(2));
        Assert.Equal("Target", target!.Reason);
        Assert.True(target.Price!.Value > 0);
        Assert.False(broker.HasOpenPosition);
    }
    [Theory]
    [InlineData(106, 100)]
    [InlineData(101, 96)]
    public void DelayedProtectionCannotMutateAccount(decimal high, decimal low)
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var risk = broker.Account.ReservedRiskUsd;
        Assert.Throws<ArgumentException>(() =>
            broker.ObserveMinute(Bar(1, 101, high, low, 101), _decision.AddMinutes(11)));
        Assert.True(broker.HasOpenPosition);
        Assert.Equal(risk, broker.Account.ReservedRiskUsd);
        Assert.Equal(2200, broker.Account.BalanceUsd);
    }
    [Fact]
    public void AmbiguousMinuteDoesNotCloseOrReleaseReservation()
    {
        var broker = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Null(broker.Submit(Order()));
        Assert.Equal("Filled", broker.ObserveOpen(_decision.AddMinutes(1), 101)!.Kind);
        var bar = Bar(1, 101, 106, 96, 101);
        Assert.Throws<InvalidOperationException>(() => broker.ObserveMinute(bar, _decision.AddMinutes(2)));
        Assert.True(broker.HasOpenPosition);
        Assert.NotNull(broker.Account.Reservation);
        Assert.Equal("Stop", broker.ObserveMinute(bar, _decision.AddMinutes(2), false)!.Reason);
    }
}
