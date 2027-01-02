using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuFuturesBrokerTests
{
    [Fact]
    public void SameBarEntryAndStopAreReconciled()
    {
        var broker = new IchimokuFuturesBroker(5000, 1, conservativeIntrabar: true);
        var signal = new IchimokuSignal(true, 100, 99, 102, 1);
        var input = new FuturesRiskInput(100, 99, true, 5000, 7.25m, 1, 4000, 400, 4, 1);
        var time = DateTimeOffset.UnixEpoch;
        broker.Submit(signal, input, time, time.AddMinutes(10), time.AddMinutes(20));
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var bar = new Candle(es, time, time.AddMinutes(1), time.AddMinutes(1), 100.25m, 102, 99, 100, 1);
        var result = broker.Observe(bar, bar.AvailableAtUtc, 100, 100, null)!;
        Assert.Equal(100m, result.SameBarEntryPrice);
        Assert.Equal(98.75m, result.FillPrice);
        Assert.Equal(-7.25m, result.NetUsd);
        Assert.Null(broker.Account.Reservation);
        Assert.Equal(1, broker.AmbiguousMinutes);
    }

    [Fact]
    public void SuspensionCancelsPendingEntryAndReleasesCash()
    {
        var broker = new IchimokuFuturesBroker(5000, 0);
        var signal = new IchimokuSignal(true, 100, 99, 102, 1);
        var input = new FuturesRiskInput(100, 99, true, 5000, 10, 0, 4000, 400, 4, 1);
        broker.Submit(signal, input, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(10),
            DateTimeOffset.UnixEpoch.AddMinutes(20));
        broker.Suspend();
        Assert.Null(broker.Account.Reservation);
        Assert.Equal(5000, broker.Account.AvailableUsd);
    }

    [Fact]
    public void ReservesThenClosesAtGapEvenWhenSuspended()
    {
        var broker = new IchimokuFuturesBroker(5000, 1);
        var signal = new IchimokuSignal(true, 100, 99, 102, 1);
        var input = new FuturesRiskInput(100, 99, true, 5000, 7.25m, 1, 4000, 400, 4, 1);
        var time = DateTimeOffset.UnixEpoch;
        var size = broker.Submit(signal, input, time, time.AddMinutes(10), time.AddMinutes(20));
        Assert.Equal("MES", size.Contract);
        Assert.Equal(4599m, broker.Account.AvailableUsd);
        var es = new Instrument("ES", "CME", "USD", 0.25m);
        var first = new Candle(es, time, time.AddMinutes(1), time.AddMinutes(1), 100, 100.5m, 100, 100.25m, 1);
        Assert.Equal("Filled", broker.Observe(first, first.AvailableAtUtc, 100, 100, null)!.Execution.Kind);
        Assert.Equal(5001.5m, broker.Account.EquityUsd(100.5m));
        Assert.Equal(5000m, broker.Account.BalanceUsd);
        broker.Suspend();
        var next = new Candle(es, time.AddMinutes(1), time.AddMinutes(2), time.AddMinutes(2), 98, 98.5m, 97.75m, 98, 1);
        var closed = broker.Observe(next, next.AvailableAtUtc, 100, 100, null)!;
        Assert.Equal("Closed", closed.Execution.Kind);
        Assert.Equal(97.75m, closed.FillPrice);
        Assert.Equal(-12.25m, closed.NetUsd);
        Assert.Equal(4987.75m, broker.Account.BalanceUsd);
        Assert.Null(broker.Account.Reservation);
        Assert.Equal("Suspended", broker.Submit(signal, input, time.AddMinutes(2), time.AddMinutes(10), time.AddMinutes(20)).Refusal);
    }

    [Fact]
    public void FailedSubmissionReleasesReservation()
    {
        var broker = new IchimokuFuturesBroker(5000, 0);
        var signal = new IchimokuSignal(true, 100, 99, 102, 1);
        var input = new FuturesRiskInput(100, 99, true, 5000, 10, 0, 4000, 400, 4, 1);
        Assert.Throws<ArgumentException>(() => broker.Submit(signal, input, DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch));
        Assert.Equal(5000, broker.Account.AvailableUsd);
    }
}
