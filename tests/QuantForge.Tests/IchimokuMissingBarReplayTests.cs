using System.Text.Json;
using QuantForge.Core.Market;
using Xunit;

namespace QuantForge.Tests;

public sealed class IchimokuMissingBarReplayTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    private static readonly DateTimeOffset _signalAt = new(2024, 1, 8, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _signalAt.AddMinutes(-78 * 15);
    private static readonly IchimokuReplayOptions _options = new(50000, 50, 4000, 400, 4, 1, 0, TimeZoneInfo.Utc);
    private static readonly Candle _prior = new(_es, _start.AddDays(-1), _start, _start, 100, 110, 90, 100, 1);

    private static IchimokuReplayMinute Frame(
        DateTimeOffset at,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        bool missingBarBefore = false
    ) {
        var bar = new Candle(_es, at, at.AddMinutes(1), at.AddMinutes(1), open, high, low, close, 1);
        return new(bar, _prior, _signalAt.AddDays(3), MissingBarBefore: missingBarBefore,
            MissingBarMinutesBefore: missingBarBefore ? [at.AddMinutes(-1)] : null);
    }

    private static IEnumerable<IchimokuReplayMinute> WarmupAndSignal()
    {
        for (var at = _start; at < _signalAt; at = at.AddMinutes(1))
            yield return Frame(at, 100, 100.25m, 99.75m, 100);
        yield return Frame(_signalAt, 100, 101, 100, 101);
    }

    [Fact]
    public void MissingBarIsRejectedUnlessExplicitlyEnabled()
    {
        IchimokuReplayMinute[] rows =
        [
            Frame(_start, 100, 100.25m, 99.75m, 100),
            Frame(_start.AddMinutes(2), 100, 100.25m, 99.75m, 100, missingBarBefore: true)
        ];
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run(rows, _options));
        var report = IchimokuReplay.Run(rows, _options, allowMissingBarMinutes: true);
        Assert.Equal("DeclaredAbsentFlatReset", report.MissingBarPolicy);
        Assert.Equal(1, report.MissingBarResets);
        var missing = Assert.Single(report.MissingBars!);
        Assert.Equal(_start.AddMinutes(1), missing.StartUtc);
        Assert.Equal(_start.AddMinutes(3), missing.DetectedAtUtc);
        Assert.Null(missing.ContractId);
        Assert.Empty(report.Decisions);
        Assert.Empty(report.Trades);
    }

    [Fact]
    public void MissingMinutesAreRecordedAtResumeAvailabilityWithTheirContract()
    {
        var first = Frame(_start, 100, 100.25m, 99.75m, 100);
        var resume = Frame(_start.AddMinutes(4), 100, 100.25m, 99.75m, 100, missingBarBefore: true)
            with { MissingBarMinutesBefore = [_start.AddMinutes(1), _start.AddMinutes(2), _start.AddMinutes(3)] };
        var schedule = new FuturesRollSchedule([new("ESH4", _start, _start.AddMinutes(5), _start)]);
        var report = IchimokuReplay.Run([first, resume], _options, schedule, allowMissingBarMinutes: true);
        Assert.Equal(1, report.MissingBarResets);
        Assert.Equal(new[] { _start.AddMinutes(1), _start.AddMinutes(2), _start.AddMinutes(3) },
            report.MissingBars!.Select(item => item.StartUtc));
        Assert.All(report.MissingBars!, item =>
        {
            Assert.Equal(_start.AddMinutes(5), item.DetectedAtUtc);
            Assert.Equal("ESH4", item.ContractId);
        });
    }

    [Fact]
    public void MissingMinutesRequireAFlagAndAnOrderedValidUtcListInsideTheGap()
    {
        var first = Frame(_start, 100, 100.25m, 99.75m, 100);
        var resume = Frame(_start.AddMinutes(4), 100, 100.25m, 99.75m, 100, missingBarBefore: true);
        IReadOnlyList<DateTimeOffset>?[] invalidLists =
        [
            null,
            [],
            [_start],
            [_start.AddMinutes(4)],
            [_start.AddMinutes(2), _start.AddMinutes(1)],
            [_start.AddMinutes(1), _start.AddMinutes(1)],
            [_start.AddMinutes(1).AddSeconds(1)],
            [_start.AddMinutes(1).ToOffset(TimeSpan.FromHours(1))]
        ];
        foreach (var list in invalidLists)
            Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run(
                [first, resume with { MissingBarMinutesBefore = list }], _options, allowMissingBarMinutes: true));
        Assert.Throws<InvalidOperationException>(() => IchimokuReplay.Run(
            [first, resume with { MissingBarBefore = false }], _options, allowMissingBarMinutes: true));
    }

    [Fact]
    public void MissingMinuteListMustCoverTheEntireInterval()
    {
        var first = Frame(_start, 100, 100.25m, 99.75m, 100);
        var resume = Frame(_start.AddMinutes(4), 100, 100.25m, 99.75m, 100, missingBarBefore: true)
            with { MissingBarMinutesBefore = [_start.AddMinutes(1), _start.AddMinutes(2)] };
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([first, resume], _options, allowMissingBarMinutes: true));
        Assert.Contains("partiellement déclaré", error.Message);
        var nonconsecutive = resume with { MissingBarMinutesBefore = [_start.AddMinutes(1), _start.AddMinutes(3)] };
        Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([first, nonconsecutive], _options, allowMissingBarMinutes: true));
    }

    [Fact]
    public void MissingMinuteAndScheduledBreakCannotCoincide()
    {
        var first = Frame(_start, 100, 100.25m, 99.75m, 100);
        var resume = Frame(_start.AddMinutes(2), 100, 100.25m, 99.75m, 100, missingBarBefore: true)
            with { ScheduledBreak = true };
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([first, resume], _options, allowMissingBarMinutes: true));
        Assert.Contains("pause simultanées", error.Message);
    }

    [Fact]
    public void MissingMinuteAndContractChangeAtTheSameResumeAreRejected()
    {
        var first = Frame(_start, 100, 100.25m, 99.75m, 100);
        var resume = Frame(_start.AddMinutes(2), 100, 100.25m, 99.75m, 100, missingBarBefore: true);
        var schedule = new FuturesRollSchedule([
            new("ESH4", _start, _start.AddMinutes(2), _start),
            new("ESM4", _start.AddMinutes(2), _start.AddMinutes(3), _start)
        ]);
        Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([first, resume], _options, schedule, allowMissingBarMinutes: true));
    }

    [Fact]
    public void MissingFlagRequiresAPreviousBarAndARealTimeInterval()
    {
        var firstFlagged = Frame(_start, 100, 100.25m, 99.75m, 100, missingBarBefore: true);
        Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run([firstFlagged], _options, allowMissingBarMinutes: true));
        IchimokuReplayMinute[] contiguous =
        [
            Frame(_start, 100, 100.25m, 99.75m, 100),
            Frame(_start.AddMinutes(1), 100, 100.25m, 99.75m, 100, missingBarBefore: true)
        ];
        Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(contiguous, _options, allowMissingBarMinutes: true));
    }

    [Fact]
    public void MissingMinuteResetsWarmIndicatorsAndRequiresFullWarmup()
    {
        var resumedAt = _signalAt;
        var secondSignalAt = resumedAt.AddMinutes(78 * 15);
        var baseline = WarmupAndSignal().ToArray();
        var rows = new List<IchimokuReplayMinute>();
        for (var at = _start; at < resumedAt.AddMinutes(-1); at = at.AddMinutes(1))
            rows.Add(Frame(at, 100, 100.25m, 99.75m, 100));
        rows.Add(Frame(resumedAt, 100, 101, 100, 101, missingBarBefore: true));
        for (var at = resumedAt.AddMinutes(1); at < secondSignalAt; at = at.AddMinutes(1))
            rows.Add(Frame(at, 100, 100.25m, 99.75m, 100));
        rows.Add(Frame(secondSignalAt, 100, 101, 100, 101));

        var noRisk = _options with { RiskBudgetUsd = 0 };
        Assert.Single(IchimokuReplay.Run(baseline, noRisk).Decisions);
        var report = IchimokuReplay.Run(rows, noRisk, allowMissingBarMinutes: true);
        var decision = Assert.Single(report.Decisions);
        Assert.Equal(secondSignalAt.AddMinutes(1), decision.AtUtc);
        Assert.Equal(1, report.MissingBarResets);
    }

    [Fact]
    public void MissingMinuteRejectsPendingOrder()
    {
        var prefix = WarmupAndSignal().ToArray();
        var beforeGap = IchimokuReplay.Run(prefix, _options);
        Assert.NotNull(beforeGap.FinalReservation);
        Assert.False(beforeGap.HasOpenPosition);
        var rows = prefix.Append(Frame(_signalAt.AddMinutes(2), 101, 101, 100.5m, 101, missingBarBefore: true));
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, allowMissingBarMinutes: true));
        Assert.Contains("Engagement actif", error.Message);
    }

    [Fact]
    public void MissingMinuteRejectsOpenPosition()
    {
        var prefix = WarmupAndSignal().Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101)).ToArray();
        var beforeGap = IchimokuReplay.Run(prefix, _options);
        Assert.NotNull(beforeGap.FinalReservation);
        Assert.True(beforeGap.HasOpenPosition);
        var rows = prefix.Append(Frame(_signalAt.AddMinutes(3), 101, 101, 100.5m, 101, missingBarBefore: true));
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, allowMissingBarMinutes: true));
        Assert.Contains("Engagement actif", error.Message);
    }

    [Fact]
    public void ActiveCommitmentErrorIdentifiesFirstMissingMinuteAndContract()
    {
        var seed = Frame(_start.AddDays(-1), 100, 100.25m, 99.75m, 100) with { PriorSession = null };
        var warmup = WarmupAndSignal().ToArray();
        warmup[0] = warmup[0] with { ScheduledBreak = true };
        var rows = new[] { seed }.Concat(warmup).Append(
            Frame(_signalAt.AddMinutes(2), 101, 101, 100.5m, 101, missingBarBefore: true));
        var schedule = new FuturesRollSchedule([
            new("ESH4", _start.AddDays(-1), _signalAt.AddMinutes(3), _start.AddDays(-1))
        ]);
        var error = Assert.Throws<InvalidOperationException>(() =>
            IchimokuReplay.Run(rows, _options, schedule, allowMissingBarMinutes: true));
        Assert.Contains(_signalAt.AddMinutes(1).ToString("O"), error.Message);
        Assert.Contains("contrat ESH4", error.Message);
    }

    [Fact]
    public void ExistingWitnessOutputIsUnchangedWhenModeIsNotEnabled()
    {
        var rows = WarmupAndSignal()
            .Append(Frame(_signalAt.AddMinutes(1), 101, 101, 100.5m, 101))
            .Append(Frame(_signalAt.AddMinutes(2), 101, 109, 101, 108.5m));
        var implicitDefault = IchimokuReplay.Run(rows, _options);
        var explicitDefault = IchimokuReplay.Run(rows, _options, allowMissingBarMinutes: false);
        var json = JsonSerializer.Serialize(implicitDefault);
        Assert.Equal(JsonSerializer.Serialize(explicitDefault), json);
        Assert.DoesNotContain("MissingBarPolicy", json);
        Assert.DoesNotContain("MissingBarResets", json);
        Assert.DoesNotContain("MissingBars", json);
        Assert.Equal(50037.75m, implicitDefault.BalanceUsd);
        Assert.Single(implicitDefault.Trades);
    }
}
