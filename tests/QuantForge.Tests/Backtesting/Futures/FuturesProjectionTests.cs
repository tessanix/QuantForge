using QuantForge.Backtesting;
using QuantForge.Core.Market;
using QuantForge.Core.Risk;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class FuturesProjectionTests
{
    private static readonly Instrument _instrument = new("ES", "CME", "USD", 0.25m);

    [Theory]
    [InlineData(true, "MES", 1, 1)]
    [InlineData(false, "MES", 2, 1)]
    [InlineData(true, "ES", 2, 2)]
    [InlineData(false, "ES", 2, 0)]
    public void BothBrokersProjectTheActualSettlementOnce(
        bool isLong,
        string contract,
        int quantity,
        int slippage
    ) {
        const decimal Entry = 5000m;
        var start = DateTimeOffset.UnixEpoch;
        var open = start.AddMinutes(1);
        var end = open.AddMinutes(1);
        var sign = isLong ? 1 : -1;
        var target = Entry + sign;
        var stop = Entry - sign;
        var initial = contract == "ES" ? 50000m : 2200m;
        var tickUsd = contract == "ES" ? 12.5m : 1.25m;
        var fee = contract == "ES" ? 4m : 1m;
        var budget = quantity * ((4 + slippage) * tickUsd + fee);
        // Rendre la marge de l'autre contrat inaccessible pour isoler sa valeur de tick.
        var risk = new FuturesRiskInput(Entry, stop, isLong, initial, budget, slippage,
            contract == "ES" ? 10000m : 60000m, contract == "MES" ? 1000m : 60000m, 4m, 1m);
        var ichi = new IchimokuFuturesBroker(initial, slippage);
        var ict = new IctFuturesBroker(_instrument, initial, slippage);
        var size = ichi.Submit(new IchimokuSignal(isLong, Entry, stop, target, 0), risk, start,
            start.AddMinutes(5), start.AddMinutes(10));
        Assert.Null(ict.Submit(new(risk, 1, start, start.AddMinutes(5), start.AddMinutes(10))));
        Assert.Equal(contract, size.Contract);
        Assert.Equal(quantity, size.Quantity);
        Assert.NotNull(ichi.Account.Reservation);
        Assert.Null(ict.Account.Reservation);
        Assert.Equal(initial, ichi.ProjectedEquityUsd(target));
        Assert.Equal(initial, ict.ProjectedEquityUsd(target));

        var first = new Candle(_instrument, start, open, open, Entry, Entry, Entry, Entry, 1);
        Assert.Equal("Filled", ichi.Observe(first, open, Entry, Entry, null)!.Execution.Kind);
        Assert.Equal("Filled", ict.ObserveOpen(open, Entry)!.Kind);
        Assert.Equal(size, ict.Account.Reservation);
        var projected = initial + quantity * ((4 - slippage) * tickUsd - fee);
        Assert.Equal(projected, ichi.ProjectedEquityUsd(target));
        Assert.Equal(projected, ict.ProjectedEquityUsd(target));
        Assert.Equal(initial - budget, ichi.ProjectedEquityUsd(stop));
        Assert.Equal(initial - budget, ict.ProjectedEquityUsd(stop));
        Assert.Equal(initial, ichi.Account.BalanceUsd);
        Assert.Equal(initial, ict.Account.BalanceUsd);

        ichi.Suspend();
        ict.Suspend();
        var last = new Candle(_instrument, open, end, end, Entry, Math.Max(Entry, target),
            Math.Min(Entry, target), target, 1);
        Assert.Equal("Closed", ichi.Observe(last, end, Entry, Entry, null)!.Execution.Kind);
        Assert.Equal("Closed", ict.ObserveMinute(last, end)!.Kind);
        foreach (var account in new[] { ichi.Account, ict.Account })
        {
            Assert.Null(account.Reservation);
            Assert.Equal(0m, account.ReservedRiskUsd);
            Assert.Equal(projected, account.BalanceUsd);
            Assert.Equal(projected, account.AvailableUsd);
        }
        Assert.Equal(projected, ichi.ProjectedEquityUsd(Entry));
        Assert.Equal(projected, ict.ProjectedEquityUsd(Entry));
    }

    [Fact]
    public void MarkValidationStaysSpecificToEachBroker()
    {
        var ichi = new IchimokuFuturesBroker(2200, 1);
        var ict = new IctFuturesBroker(_instrument, 2200, 1);
        Assert.Equal(2200m, ichi.ProjectedEquityUsd(5000.01m));
        Assert.Throws<ArgumentException>(() => ict.ProjectedEquityUsd(5000.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => ichi.ProjectedEquityUsd(0m));
        Assert.Throws<ArgumentException>(() => ict.ProjectedEquityUsd(0m));
    }
}
