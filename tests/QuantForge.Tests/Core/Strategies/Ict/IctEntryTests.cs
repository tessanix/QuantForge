using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IctEntryTests
{
    private static readonly Instrument _es = new("ES", "XCME", "USD", 0.25m);
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 15, 0, 0, TimeSpan.Zero);
    private static readonly IctEntryParameters _parameters = new();

    [Fact]
    public void LongUsesCompletedInputsAndSelectsLargestReachableReward()
    {
        var input = LongInputs();
        var decision = IctEntry.Evaluate(input, _parameters, _start.AddMinutes(5));
        Assert.Null(decision.Refusal);
        Assert.Equal(new IctEntrySignal(IctEntrySide.Long, 5, 15, 3), decision.Signal);
        var oneR = input with { PreviousWeek = Bar(_start.AddDays(-8), _start.AddDays(-1), 100, 110, 90, 101) };
        Assert.Equal(1, IctEntry.Evaluate(oneR, _parameters, _start.AddMinutes(5)).Signal!.RewardRatio);
    }

    [Fact]
    public void ObjectiveDistanceUsesInclusiveBoundaryAndRefusesInsufficientLevels()
    {
        var input = LongInputs();
        var atOneR = input with { PreviousWeek = Bar(_start.AddDays(-8), _start.AddDays(-1), 100, 108, 90, 101) };
        Assert.Equal(1, IctEntry.Evaluate(atOneR, _parameters, _start.AddMinutes(5)).Signal!.RewardRatio);
        var belowOneR = input with { PreviousWeek = Bar(_start.AddDays(-8), _start.AddDays(-1), 100, 107, 90, 101) };
        Assert.Equal("NoTarget", IctEntry.Evaluate(belowOneR, _parameters, _start.AddMinutes(5)).Refusal);
    }
    [Fact]
    public void ShortRetainsHistoricalAsymmetryWithoutBreakout()
    {
        var input = ShortInputs();
        Assert.True(input.CurrentM5.Close >= input.SwingTrend.Lows[^1].Price);
        Assert.True(input.CurrentM5.Close >= input.SwingTrend.Highs[^2].Price);
        var result = IctEntry.Evaluate(input, _parameters, _start.AddMinutes(5));
        Assert.Equal(IctEntrySide.Short, result.Signal!.Side);
        Assert.Equal(7, result.Signal.RiskPoints);
    }

    [Fact]
    public void EqualityAtAtrThresholdAndStrictBreakoutAreRejected()
    {
        var input = LongInputs();
        Assert.Equal("AtrTooLow", IctEntry.Evaluate(input with { AtrPoints = 0.5m }, _parameters, _start.AddMinutes(5)).Refusal);
        var same = input.SwingTrend with { Highs = Swings(103, 103), Lows = Swings(103, 103) };
        Assert.Equal("BreakoutMissing", IctEntry.Evaluate(input with { SwingTrend = same }, _parameters, _start.AddMinutes(5)).Refusal);
    }

    [Fact]
    public void UnreceivedInputsCannotProduceASignal()
    {
        var input = LongInputs();
        Assert.Equal("DataUnavailable", IctEntry.Evaluate(input, _parameters, _start.AddMinutes(4)).Refusal);
        var delayed = input with { AtrAvailableAtUtc = _start.AddMinutes(6) };
        Assert.Equal("DataUnavailable", IctEntry.Evaluate(delayed, _parameters, _start.AddMinutes(5)).Refusal);
        var offTickFuture = Bar(_start, _start.AddMinutes(5), 100, 104.01m, 99, 103);
        var badFuture = input with { CurrentM5 = offTickFuture, AtrPoints = -1 };
        Assert.Equal("DataUnavailable", IctEntry.Evaluate(badFuture, _parameters, _start.AddMinutes(4)).Refusal);
    }

    [Fact]
    public void EarlierDayIsIgnoredUnlessTheBiasNeedsIt()
    {
        var input = LongInputs();
        var future = Bar(_start.AddDays(1), _start.AddDays(2), 100, 103.01m, 99, 102);
        Assert.Equal(IctEntry.Evaluate(input, _parameters, _start.AddMinutes(5)),
            IctEntry.Evaluate(input with { EarlierDay = future }, _parameters, _start.AddMinutes(5)));
        var doubleWick = Bar(_start.AddDays(-1), _start.AddHours(-1), 100, 103, 98, 101);
        Assert.Equal("DataUnavailable", IctEntry.Evaluate(input with { PreviousDay = doubleWick, EarlierDay = future },
            _parameters, _start.AddMinutes(5)).Refusal);
        var invalidEarlier = Bar(_start.AddDays(-3), _start.AddDays(-2), 100, 103.01m, 99, 102);
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { PreviousDay = doubleWick, EarlierDay = invalidEarlier },
            _parameters, _start.AddMinutes(5)));
    }

    [Fact]
    public void WindowAndExistingExposureAreExplicitRefusals()
    {
        var input = LongInputs();
        Assert.Equal("WindowAlreadyUsed", IctEntry.Evaluate(input with { WindowAlreadyUsed = true }, _parameters, _start.AddMinutes(5)).Refusal);
        Assert.Equal("PositionOpen", IctEntry.Evaluate(input with { PositionOpen = true }, _parameters, _start.AddMinutes(5)).Refusal);
    }

    [Fact]
    public void InconsistentCurrentAggregateAndFutureConfirmationAreRejected()
    {
        var input = LongInputs();
        var wrongH4 = Bar(_start.AddMinutes(-5), _start.AddMinutes(5), 101, 104, 98, 103);
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { PartialH4 = wrongH4 }, _parameters, _start.AddMinutes(5)));
        var future = input.SwingTrend with { Highs = [new IctSwing(_start, _start.AddMinutes(6), 104), new IctSwing(_start, _start.AddMinutes(6), 105)] };
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { SwingTrend = future }, _parameters, _start.AddMinutes(5)));
    }

    [Fact]
    public void SwingConfirmationAndOrderingMustBeCausal()
    {
        var input = LongInputs();
        var premature = input.SwingTrend with { Highs = [new IctSwing(_start.AddMinutes(-15), _start.AddMinutes(-11), 110), new IctSwing(_start.AddMinutes(-10), _start, 108)] };
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { SwingTrend = premature }, _parameters, _start.AddMinutes(5)));
        var misaligned = input.SwingTrend with { Highs = [new IctSwing(_start.AddMinutes(-14), _start.AddMinutes(-9), 110), new IctSwing(_start.AddMinutes(-10), _start, 108)] };
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { SwingTrend = misaligned }, _parameters, _start.AddMinutes(5)));
        var reversed = input.SwingTrend with { Highs = [input.SwingTrend.Highs[1], input.SwingTrend.Highs[0]] };
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { SwingTrend = reversed }, _parameters, _start.AddMinutes(5)));
    }

    [Fact]
    public void OffTickPricesAreRejected()
    {
        var input = LongInputs();
        var bad = Bar(_start, _start.AddMinutes(5), 100, 104.01m, 99, 103);
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { CurrentM5 = bad }, _parameters, _start.AddMinutes(5)));
        var offTickSwing = input.SwingTrend with { Highs = Swings(110.01m, 108) };
        Assert.Throws<ArgumentException>(() => IctEntry.Evaluate(input with { SwingTrend = offTickSwing }, _parameters, _start.AddMinutes(5)));
    }

    [Theory]
    [InlineData("2023-01-03T14:55:00Z", "2023-01-03T11:00:00Z", "2023-01-03T05:00:00Z", "OutsideWindow")]
    [InlineData("2023-01-03T15:00:00Z", "2023-01-03T15:00:00Z", "2023-01-03T05:00:00Z", null)]
    [InlineData("2023-01-03T19:00:00Z", "2023-01-03T19:00:00Z", "2023-01-03T05:00:00Z", null)]
    [InlineData("2023-01-03T21:00:00Z", "2023-01-03T19:00:00Z", "2023-01-03T05:00:00Z", null)]
    [InlineData("2023-01-03T21:05:00Z", "2023-01-03T19:00:00Z", "2023-01-03T05:00:00Z", "OutsideWindow")]
    [InlineData("2023-03-13T14:00:00Z", "2023-03-13T14:00:00Z", "2023-03-13T04:00:00Z", null)]
    public void NewYorkWindowUsesM5StartAndDaylightSaving(
        string startText,
        string h4Text,
        string midnightText,
        string? refusal
    ) {
        var start = DateTimeOffset.Parse(startText);
        var h4Start = DateTimeOffset.Parse(h4Text);
        var midnight = DateTimeOffset.Parse(midnightText);
        var end = start.AddMinutes(5);
        IctSwing[] swings(decimal a, decimal b) =>
            [new(start.AddMinutes(-15), start.AddMinutes(-10), a), new(start.AddMinutes(-10), start, b)];
        var input = new IctEntryInputs(
            Bar(start, end, 100, 104, 99, 103), Bar(h4Start, end, 101, 104, 98, 103),
            Bar(start.AddDays(-1), start.AddHours(-1), 100, 103, 99, 102), null,
            Bar(start.AddDays(-8), start.AddDays(-1), 100, 120, 90, 101),
            Bar(midnight, end, 100, 104, 98, 103), 1, end,
            new IctSwingTrendResult(IctTrend.Bearish, swings(110, 108), swings(99, 98)), end,
            false, false);
        Assert.Equal(refusal, IctEntry.Evaluate(input, _parameters, end).Refusal);
    }

    private static IctEntryInputs LongInputs()
    {
        var end = _start.AddMinutes(5);
        return new IctEntryInputs(
            Bar(_start, end, 100, 104, 99, 103),
            Bar(_start, end, 101, 104, 98, 103),
            Bar(_start.AddDays(-1), _start.AddHours(-1), 100, 103, 99, 102), null,
            Bar(_start.AddDays(-8), _start.AddDays(-1), 100, 120, 90, 101),
            Bar(new DateTimeOffset(2023, 1, 3, 5, 0, 0, TimeSpan.Zero), end, 100, 104, 98, 103),
            1, end, new IctSwingTrendResult(IctTrend.Bearish, Swings(110, 108), Swings(99, 98)), end,
            false, false);
    }

    private static IctEntryInputs ShortInputs()
    {
        var end = _start.AddMinutes(5);
        return new IctEntryInputs(
            Bar(_start, end, 100, 103, 97, 98),
            Bar(_start, end, 101, 105, 97, 98),
            Bar(_start.AddDays(-1), _start.AddHours(-1), 102, 103, 99, 100), null,
            Bar(_start.AddDays(-8), _start.AddDays(-1), 100, 120, 70, 101),
            Bar(new DateTimeOffset(2023, 1, 3, 5, 0, 0, TimeSpan.Zero), end, 100, 105, 97, 98),
            1, end, new IctSwingTrendResult(IctTrend.Bullish, Swings(95, 96), Swings(90, 91)), end,
            false, false);
    }

    private static IctSwing[] Swings(decimal first, decimal second) =>
        [new(_start.AddMinutes(-15), _start.AddMinutes(-10), first),
         new(_start.AddMinutes(-10), _start, second)];

    private static Candle Bar(DateTimeOffset start, DateTimeOffset end, decimal open, decimal high, decimal low, decimal close) =>
        new(_es, start, end, end, open, high, low, close, 100);
}
