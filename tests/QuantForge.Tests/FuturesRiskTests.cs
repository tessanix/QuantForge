using QuantForge.Core.Risk;
using Xunit;

namespace QuantForge.Tests;

public sealed class FuturesRiskTests
{
    private static readonly FuturesRiskInput _input = new(
        5000m, 4999m, true, 5000m, 100m, 1, 4000m, 400m, 4m, 1m);

    [Fact]
    public void ChoosesMostRiskWithinBothBudgetsIncludingCosts()
    {
        var result = FuturesRisk.Size(_input);
        Assert.Equal("MES", result.Contract);
        Assert.Equal(12, result.Quantity);
        Assert.Equal(4800m, result.MarginUsd);
        Assert.Equal(12m, result.RoundTripFeesUsd);
        Assert.Equal(87m, result.RiskUsd);
    }

    [Fact]
    public void ExactBoundaryFitsAndBelowBoundaryRefuses()
    {
        var input = _input with { AvailableMarginUsd = 401m, AvailableRiskUsd = 7.25m };
        Assert.Equal(1, FuturesRisk.Size(input).Quantity);
        Assert.Equal("InsufficientRiskBudget", FuturesRisk.Size(input with { AvailableRiskUsd = 7.24m }).Refusal);
        Assert.Equal("InsufficientMargin", FuturesRisk.Size(input with { AvailableMarginUsd = 400m }).Refusal);
    }

    [Fact]
    public void ShortAndLongHaveSameRiskAndTiePrefersStandard()
    {
        var input = _input with
        {
            AvailableMarginUsd = 4004m,
            AvailableRiskUsd = 66.5m,
            EsRoundTripFeeUsd = 4m,
            MesRoundTripFeeUsd = 6.4m
        };
        var longResult = FuturesRisk.Size(input);
        var shortResult = FuturesRisk.Size(input with { IsLong = false, StopPrice = 5001m });
        Assert.Equal("ES", longResult.Contract);
        Assert.Equal(1, longResult.Quantity);
        Assert.Equal(longResult, shortResult);
    }

    [Fact]
    public void RejectsWrongSideAndNonTickPrices()
    {
        Assert.Throws<ArgumentException>(() => FuturesRisk.Size(_input with { StopPrice = 5001m }));
        Assert.Throws<ArgumentException>(() => FuturesRisk.Size(_input with { EntryPrice = 5000.01m }));
        Assert.Throws<ArgumentException>(() => FuturesRisk.Size(_input with { MesMarginUsd = 0 }));
        Assert.Throws<ArgumentException>(() => FuturesRisk.Size(_input with { ExitSlippageTicks = -1 }));
    }

    [Fact]
    public void DifferentContractsMayEachFailDifferentBudget()
    {
        var input = _input with { AvailableMarginUsd = 500m, AvailableRiskUsd = 63m,
            EsRoundTripFeeUsd = 0m, MesRoundTripFeeUsd = 100m };
        Assert.Equal("NoContractFits", FuturesRisk.Size(input).Refusal);
    }
}
