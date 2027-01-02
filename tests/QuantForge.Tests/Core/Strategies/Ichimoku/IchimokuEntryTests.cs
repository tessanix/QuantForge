using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuEntryTests
{
    private static readonly DateTimeOffset _start = new(2023, 1, 3, 7, 59, 0, TimeSpan.FromHours(-5));

    private static IchimokuSnapshot LongSetup => new(
        _start, _start.AddMinutes(1), 98, 100, 1, 98, 98, 99,
        97, 96, 95, 98, 102, 101, [91, 123, 130]
    );

    private static IchimokuSignal? Evaluate(IchimokuSnapshot snapshot) =>
        IchimokuEntry.Evaluate(snapshot, snapshot.AvailableAt.ToUniversalTime());

    [Theory]
    [InlineData(31, 99.75, 90, 107.5, 1)]
    [InlineData(80, 99.5, 87.5, 110, 2)]
    [InlineData(200, 98, 82.5, 110, 8)]
    [InlineData(230, 98.5, 80, 120, 6)]
    [InlineData(600, 100, 85, 120, 0)]
    public void AtrBoundariesKeepProtectionAnchoredToSignalClose(
        int hundredths,
        decimal entry,
        decimal stop,
        decimal target,
        int offset
    ) {
        var signal = Evaluate(LongSetup with { Atr = hundredths / 100m });
        Assert.Equal(new IchimokuSignal(true, entry, stop, target, offset), signal);
    }

    [Fact]
    public void ShortRequiresSupportStrictlyBeyondTargetWhenVolatile()
    {
        var setup = LongSetup with
        {
            Open = 102, Atr = 5, Tenkan = 101, PreviousTenkan = 102, Kijun = 102,
            SpanA = 102, SpanB = 101, SpanB5 = 103, SpanB15 = 104, Pivots = [79, 110]
        };
        Assert.Equal(new IchimokuSignal(false, 101.5m, 120, 80, 6), Evaluate(setup));
        Assert.Null(Evaluate(setup with { Pivots = [79, 80, 110] }));
        Assert.Null(Evaluate(setup with { Pivots = [110], Atr = 2 }));
    }

    [Fact]
    public void ResistanceIsMandatoryEvenWhenDistanceFilterIsDisabled()
    {
        var setup = LongSetup with { Atr = 4, Pivots = [102, 125] };
        Assert.NotNull(Evaluate(setup));
        Assert.Null(Evaluate(setup with { Atr = 4.01m }));
        Assert.Null(Evaluate(setup with { Pivots = [90] }));
    }

    [Fact]
    public void SourceHourAndReceiptAreIndependent()
    {
        var delayed = LongSetup with { AvailableAt = _start.AddMinutes(2) };
        Assert.Null(IchimokuEntry.Evaluate(delayed, _start.AddMinutes(1)));
        Assert.NotNull(Evaluate(delayed));
        Assert.Null(Evaluate(LongSetup with { AvailableAt = _start }));
        Assert.Null(Evaluate(LongSetup with { MinuteStart = _start.AddDays(-3) }));
        Assert.Null(Evaluate(LongSetup with { MinuteStart = _start.AddMinutes(1), AvailableAt = _start.AddMinutes(2) }));
    }

    [Fact]
    public void MissingCrossOrCloudConfirmationRejectsSignal()
    {
        Assert.Null(Evaluate(LongSetup with { Atr = 0.3m }));
        Assert.Null(Evaluate(LongSetup with { PastSpanA = 100 }));
        Assert.Null(Evaluate(LongSetup with { SpanB5 = 100 }));
        Assert.Null(Evaluate(LongSetup with { SpanB15 = 101 }));
        Assert.Null(Evaluate(LongSetup with { SpanA = 100 }));
        Assert.Null(Evaluate(LongSetup with { PreviousTenkan = 99 }));
        Assert.Null(Evaluate(LongSetup with { Kijun = 97 }));
        Assert.Null(Evaluate(LongSetup with { Tenkan = 100 }));
    }
}
