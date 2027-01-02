using QuantForge.Core;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public class RiskBookTests
{
    private static readonly OpeningRangeBreakoutSettings Settings = new(5, 14, 1, 3, 0.1m, 500, 5, 10);
    private static readonly SizingInput Input = new(100, 3, 1, 0, 100, 0.70m, 4, 0.01m);

    [Fact]
    public async Task ConcurrentSignalsDoNotSpendTheSameCash()
    {
        var book = new RiskBook(Settings, 500.90m, 1);
        var results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => Task.Run(() => book.Reserve(i.ToString(), Input))));
        Assert.Single(results, r => r.Approved);
        Assert.All(results.Where(r => !r.Approved), r =>
        {
            Assert.Equal("InsufficientCash", r.Reason);
            Assert.Equal(0, r.Size.Shares);
        });
        Assert.Equal(0m, book.AvailableCashUsd);
    }

    [Fact]
    public async Task DuplicateAndCancellationAreIdempotent()
    {
        var book = new RiskBook(Settings, 1000, 1);
        var results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => book.Reserve("a", Input))));
        Assert.Single(results, r => r.Approved);
        Assert.Equal(19, results.Count(r => r.Reason == "DuplicateDecision"));
        Assert.Equal(2.40m, book.OpenRiskEur);
        Assert.Throws<InvalidOperationException>(() => book.Reserve("a", Input with { EntryUsd = 99 }));
        book.Cancel("a");
        book.Cancel("a");
        Assert.Equal(1000m, book.AvailableCashUsd);
        Assert.Equal(0m, book.OpenRiskEur);
        Assert.Throws<InvalidOperationException>(() => book.Close("a", 100));
    }

    [Fact]
    public void ProceedsRemainUnsettled()
    {
        var book = new RiskBook(Settings, 500.90m, 1);
        book.Reserve("a", Input);
        book.Close("a", 102);
        book.Close("a", 102);
        Assert.Equal("DuplicateDecision", book.Reserve("a", Input).Reason);
        Assert.Equal(510m, book.UnsettledUsd);
        Assert.Equal(0m, book.OpenRiskEur);
        Assert.False(book.Reserve("b", Input).Approved);
        Assert.Throws<InvalidOperationException>(() => book.Cancel("a"));
        Assert.Throws<InvalidOperationException>(() => book.Close("b", 100));
    }

    [Fact]
    public void ValidatesFxAndEnforcesOpenRisk()
    {
        var book = new RiskBook(Settings, 5000, 1);
        Assert.Throws<ArgumentException>(() => book.Reserve("x", Input with { UsdPerEur = 2 }));
        for (var i = 0; i < 4; i++) Assert.True(book.Reserve(i.ToString(), Input).Approved);
        Assert.Equal("OpenRiskLimit", book.Reserve("x", Input).Reason);
    }
}