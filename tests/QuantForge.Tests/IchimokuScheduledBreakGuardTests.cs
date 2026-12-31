using System.Text.Json;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuScheduledBreakGuardTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _signalAt.AddMinutes(-78 * 15);
    private static readonly IchimokuReplayOptions _options = new(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
    private static readonly Candle _prior = new(_es, _start.AddDays(-1), _start, _start, 100, 110, 90, 100, 1);

    private static IchimokuReplayMinute Frame(DateTimeOffset at, decimal open, decimal high, decimal low, decimal close,
        bool scheduledBreak = false) =>
        new(new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1), open, high, low, close, 1),
            _prior, _signalAt.AddDays(3), ScheduledBreak: scheduledBreak);

    private static IEnumerable<IchimokuReplayMinute> WarmupAndSignal()
    {
        yield return Frame(_start.AddDays(-1), 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        for (var at = _start; at < _signalAt; at = at.AddMinutes(1))
            yield return Frame(at, 100, 100.25m, 99.75m, 100, scheduledBreak: at == _start);
        yield return Frame(_signalAt, 100, 101, 100, 101);
    }

    private static FuturesRollSchedule Schedule(DateTimeOffset end) =>
        new([new("ESH4", _start.AddDays(-1), end, _start.AddDays(-1))]);

    [Theory]
    [InlineData(2)]
    [InlineData(1441)]
    public void PendingOrderIsRejectedBeforeAResumeBarCanFillIt(int minutesAfterSignal)
    {
        var prefix = WarmupAndSignal().ToArray();
        var before = IchimokuReplay.Run(prefix, _options);
        Assert.NotNull(before.FinalReservation);
        Assert.False(before.HasOpenPosition);
        Assert.Empty(before.Trades);

        var resume = _signalAt.AddMinutes(minutesAfterSignal);
        var rows = prefix.Append(Frame(resume, 101, 101, 100.5m, 101, scheduledBreak: true));
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, Schedule(resume.AddMinutes(1)), requireFlatAtBreak: true));
        Assert.Contains("Engagement actif", error.Message);
        Assert.Contains(resume.ToString("O"), error.Message);
        Assert.Contains("contrat ESH4", error.Message);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1442)]
    public void OpenPositionIsRejectedBeforeAResumeBarCanCloseIt(int minutesAfterSignal)
    {
        var prefix = WarmupAndSignal().Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        var before = IchimokuReplay.Run(prefix, _options);
        Assert.True(before.HasOpenPosition);
        Assert.Empty(before.Trades);

        var resume = _signalAt.AddMinutes(minutesAfterSignal);
        var rows = prefix.Append(Frame(resume, 101, 109, 101, 108.5m, scheduledBreak: true));
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, Schedule(resume.AddMinutes(1)), requireFlatAtBreak: true));
        Assert.Contains("Engagement actif", error.Message);
        Assert.Contains(resume.ToString("O"), error.Message);
        Assert.Contains("contrat ESH4", error.Message);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1441)]
    public void FlatAccountCanResumeWithoutSyntheticTrades(int gapMinutes)
    {
        var resume = _start.AddMinutes(gapMinutes);
        IchimokuReplayMinute[] rows =
        [
            Frame(_start, 100, 100.25m, 99.75m, 100),
            Frame(resume, 100, 100.25m, 99.75m, 100, scheduledBreak: true)
        ];
        var report = IchimokuReplay.Run(rows, _options, Schedule(resume.AddMinutes(1)), requireFlatAtBreak: true);
        Assert.Equal("RequireFlat", report.ScheduledBreakPolicy);
        Assert.Empty(report.Events);
        Assert.Empty(report.Trades);
        Assert.Null(report.FinalReservation);
        Assert.False(report.HasOpenPosition);
    }

    [Fact]
    public void DefaultModePreservesWitnessAcrossScheduledBreak()
    {
        var rows = WarmupAndSignal()
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101))
            .Append(Frame(_signalAt.AddMinutes(3), 101, 109, 101, 108.5m, scheduledBreak: true))
            .ToArray();
        var implicitDefault = IchimokuReplay.Run(rows, _options);
        var explicitDefault = IchimokuReplay.Run(rows, _options, requireFlatAtBreak: false);
        var json = JsonSerializer.Serialize(implicitDefault);
        Assert.Equal(JsonSerializer.Serialize(explicitDefault), json);
        Assert.DoesNotContain("ScheduledBreakPolicy", json);
        Assert.Equal(50037.75m, implicitDefault.BalanceUsd);
        Assert.Single(implicitDefault.Trades);
    }
}
