using QuantForge.Core;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public class PositionSizerTests
{
    private static readonly OpeningRangeBreakoutSettings Settings = new(5, 14, 1, 3, 0.1m, 500, 5, 10);
    private static readonly SizingInput Example = new(100, 3, 1.1m, 2000, 0, 0.70m, 4, 0.01m);

    [Fact]
    public void PositionCapAndRoundTripCosts()
    {
        Assert.Equal(new SizingResult(5, 99.70m, 500, 0.90m, 2.40m),
            PositionSizer.Calculate(Settings, Example));
    }

    [Theory]
    [InlineData(50090, 5)]
    [InlineData(50089, 4)]
    [InlineData(10073, 0)]
    [InlineData(0, 0)]
    public void CashIncludesFees(int cents, int expected)
    {
        var result = PositionSizer.Calculate(Settings, Example with { AvailableSettledCashUsd = cents / 100m });
        Assert.Equal(expected, result.Shares);
        Assert.True(result.NotionalUsd + result.CostsUsd <= cents / 100m);
    }

    [Theory]
    [InlineData(8, 4)]
    [InlineData(9, 1)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    public void ConcurrentRiskUsesEuroBudget(int committed, int expected)
    {
        var result = PositionSizer.Calculate(Settings, Example with { CommittedRiskEur = committed });
        Assert.Equal(expected, result.Shares);
        if (expected == 0) Assert.Equal(0m, result.RiskUsd);
    }

    [Fact]
    public void TradeRiskCapsQuantity()
    {
        var result = PositionSizer.Calculate(Settings, Example with { DailyAtrUsd = 15 });
        Assert.Equal(3, result.Shares);
        Assert.Equal(5.32m, result.RiskUsd);
    }

    [Fact]
    public void RejectsInvalidInputs()
    {
        Assert.Throws<ArgumentException>(() => PositionSizer.Calculate(Settings, Example with { UsdPerEur = 0 }));
        Assert.Throws<ArgumentException>(() => PositionSizer.Calculate(Settings, Example with { DailyAtrUsd = 1000 }));
        Assert.Throws<ArgumentException>(() => PositionSizer.Calculate(Settings with { MaxOpenRiskEur = 1 }, Example));
    }

    [Fact]
    public void RoundsStopBeforeSizing()
    {
        var result = PositionSizer.Calculate(Settings, Example with { EntryUsd = 6m, DailyAtrUsd = 0.51m });
        Assert.Equal(5.94m, result.StopUsd);
        Assert.Equal(76, result.Shares);
        Assert.True(result.RiskUsd <= 5.50m);
        Assert.True(result.RiskUsd + 0.0624m > 5.50m);
        Assert.Throws<ArgumentException>(() => PositionSizer.Calculate(Settings, Example with { TickSizeUsd = 0 }));
    }
}