using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests.Market;

public sealed class InstrumentHistoryTests
{
    private static readonly DateOnly Start = new(2023, 5, 1);
    private static readonly DateOnly Change = new(2023, 5, 2);
    private static readonly Instrument Old = new("AAA", "XNYS", "USD", .01m);
    private static readonly Instrument Current = new("BBB", "XNYS", "USD", .05m);

    [Fact]
    public void RenameAndTickChangePreserveIndicatorHistoryKey()
    {
        var history = new InstrumentHistory([
            new InstrumentPeriod("one", Current, Change),
            new InstrumentPeriod("one", Old, Start, Change)
        ]);
        Assert.Equal(Old, history.Resolve("one", Start));
        Assert.Equal(Current, history.Resolve("one", Change));
        Assert.Null(history.Resolve("one", Start.AddDays(-1)));
        Assert.Null(history.ResolveId("XNYS", "AAA", Change));
        Assert.Null(history.ResolveId("XNYS", "BBB", Start));
        Assert.Equal("one", history.ResolveId("xnys", "aaa", Start));
        Assert.Equal("one", history.ResolveId("XNYS", "BBB", Change));
    }

    [Fact]
    public void RecycledTickerDoesNotReuseIdentity()
    {
        var history = new InstrumentHistory([
            new InstrumentPeriod("one", Old, Start, Change),
            new InstrumentPeriod("two", Old, Change.AddDays(1))
        ]);
        Assert.Null(history.ResolveId("XNYS", "AAA", Change));
        Assert.Equal("two", history.ResolveId("XNYS", "AAA", Change.AddDays(1)));
    }

    [Fact]
    public void RejectsOverlapsOnEitherKeyAndEmptyIntervals()
    {
        Assert.Throws<ArgumentException>(() => new InstrumentHistory([
            new InstrumentPeriod("one", Old, Start), new InstrumentPeriod("one", Current, Change)
        ]));
        Assert.Throws<ArgumentException>(() => new InstrumentHistory([
            new InstrumentPeriod("one", Old, Start, Change.AddDays(1)), new InstrumentPeriod("two", Old, Change)
        ]));
        Assert.Throws<ArgumentException>(() => new InstrumentHistory([new InstrumentPeriod("one", Old, Start, Start)]));
    }
}