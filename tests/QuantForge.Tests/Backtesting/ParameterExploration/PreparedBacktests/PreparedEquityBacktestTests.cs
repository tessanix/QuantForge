using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using Xunit;

namespace QuantForge.Tests;

public sealed class PreparedEquityBacktestTests
{
    private static readonly OpeningRangeBreakoutSettings _strategy = new(5, 2, 1, 3, 0.1m, 500, 5, 10);
    private static readonly BacktestOptions _execution = new(500, 1, 0, 0, 20, 40, 0.05m);
    private static readonly OutputRequest _full = new(true, true);

    private static HistoryRow Row(int day) =>
        new(new DateOnly(2026, 1, day), "XYZ", 98, 99.99m, 97, 99,
            1_000_000, 1000, [100, 100, 100, 100, 101], 0.01m);

    private static PreparedEquityBacktest Prepare(params HistoryRow[] rows) =>
        new("block", rows, DemoCsv.Schedule, _strategy.LookbackSessions);

    private static Trial<EquityParameters> CreateTrial(PreparedEquityBacktest engine, int ticks = 1) =>
        new(new(ticks, engine.PreparationId, $"evaluation-{ticks}", $"trial-{ticks}"),
            new(_strategy with { TriggerTicks = ticks }, _execution, null), engine.Window, null);

    [Fact]
    public async Task ParallelRunMatchesSequentialWithFreshAndReusedPreparation()
    {
        static PreparedEquityBacktest Create() => Prepare(Row(7), Row(8), Row(9), Row(12));
        var engine = Create();
        var batch = new TrialBatch<EquityParameters>("plan", "batch", engine.PreparationId,
            Enumerable.Range(1, 16).Select(ticks => CreateTrial(engine, ticks)).ToArray());
        var expected = await SequentialTrials.Run(engine, batch, _full)
            .Select(result => JsonSerializer.Serialize(result)).ToArrayAsync();
        var fresh = Create();
        foreach (var prepared in new[] { fresh, fresh, engine })
        {
            var actual = await OrderedTrials.Run(prepared, batch, _full, 4,
                (_, result) => JsonSerializer.Serialize(result)).ToArrayAsync();
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void ReadsInputOnceAndProtectsObservationsAndScheduleFromExternalChanges()
    {
        var reads = 0;
        var rows = new[] { Row(7), Row(8), Row(9) with { MinuteLows = [100, 100, 100, 100, 101] }, Row(12) };
        var times = DemoCsv.Schedule.SecondsFromOpen.ToArray();
        IEnumerable<HistoryRow> Read()
        {
            reads++;
            foreach (var row in rows) yield return row;
        }

        var expected = EquityBacktestEngine.Run(_strategy, _execution, rows, DemoCsv.Schedule);
        var engine = new PreparedEquityBacktest("block", Read(), DemoCsv.Schedule with { SecondsFromOpen = times }, 2);
        Assert.Equal(new MeasurementWindow(
            new DateTimeOffset(2026, 1, 7, 14, 30, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 9, 14, 30, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 12, 21, 0, 0, TimeSpan.Zero)), engine.Window);
        rows[0] = Row(15);
        rows[2].Prices[0] = 0;
        rows[2].MinuteLows![0] = 0;
        times[0] = -1;
        var trial = CreateTrial(engine);
        var first = engine.Run(trial, _full, default);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(first.Trace));
        first.Trace!.Sessions.Clear();
        var second = engine.Run(trial, _full, default);
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(second.Trace));
        Assert.Equal(1, reads);
    }

    [Fact]
    public void ReversedOrderAndCompactOutputPreserveEachIndependentPortfolio()
    {
        var engine = Prepare(Row(7), Row(8), Row(9), Row(12));
        var active = CreateTrial(engine);
        var inactive = CreateTrial(engine, 2);
        var a = engine.Run(active, _full, default);
        var b = engine.Run(inactive, _full, default);
        Assert.Equal(TrialStatus.Complete, a.Status);
        Assert.Equal(10m, a.Metrics!.NetUsd);
        Assert.Equal(DrawdownBasis.SessionClose, a.Metrics.DrawdownBasis);
        Assert.False(a.Metrics.DrawdownTriggered);
        Assert.Equal(505m, a.Series![0].ClosingEquityUsd);
        Assert.Equal(505m, a.Series[1].OpeningEquityUsd);
        Assert.Equal(TrialStatus.Complete, b.Status);
        Assert.Equal(0, b.Metrics!.Trades);
        Assert.Equal(0m, b.Metrics.NetUsd);
        Assert.All(b.Series!, s => Assert.Equal(500m, s.ClosingEquityUsd));

        foreach (var previous in new[] { b, a })
        {
            var trial = previous.Key == active.Key ? active : inactive;
            var compact = engine.Run(trial, new(false, false), default);
            Assert.Equal(previous with { Trace = null, Series = null }, compact);
            var detailed = engine.Run(trial, _full, default);
            Assert.Equal(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(detailed));
        }
    }

    [Fact]
    public void LaterObservationsCannotAffectEntryAndCurrentDayVolumeOnlyAffectsNextSession()
    {
        var baseline = Prepare(Row(7), Row(8), Row(9), Row(12));
        var changed = Prepare(Row(7), Row(8), Row(9) with { Volume = 1000, Prices = [100, 150, 100, 100, 101] }, Row(12));
        var original = baseline.Run(CreateTrial(baseline), _full, default).Trace!;
        var altered = changed.Run(CreateTrial(changed), _full, default).Trace!;
        var first = Assert.Single(original.Sessions[0].Trades);
        var second = Assert.Single(altered.Sessions[0].Trades);
        Assert.True(second.MfeUsd > first.MfeUsd);
        Assert.Equal(first with { MfeUsd = second.MfeUsd }, second);
        Assert.Single(original.Sessions[1].Trades);
        Assert.Empty(altered.Sessions[1].Trades);
    }

    [Fact]
    public void DrawdownSuspensionStillAllowsExitAndDoesNotContaminateTheNextRun()
    {
        var engine = Prepare(Row(7), Row(8), Row(9) with { Prices = [100, 99, 99, 99, 99] }, Row(12));
        var initial = CreateTrial(engine);
        var locked = initial with
        {
            Parameters = initial.Parameters with { Execution = _execution with { DrawdownFraction = 0.01m } }
        };
        var result = engine.Run(locked, _full, default);
        Assert.True(result.Metrics!.DrawdownTriggered);
        Assert.Equal("Stop", Assert.Single(result.Trace!.Sessions[0].Trades).Reason);
        Assert.Empty(result.Trace.Sessions[1].Trades);
        var next = engine.Run(initial, new(true, false), default);
        Assert.False(next.Metrics!.DrawdownTriggered);
        Assert.Equal(1, next.Series![1].Trades);
        Assert.Null(next.Trace);
    }

    [Fact]
    public void RejectsIncompatibleInputsAndHonorsCancellation()
    {
        Assert.Throws<ArgumentException>(() => Prepare(Row(7), Row(8)));
        Assert.Throws<ArgumentException>(() => Prepare(Row(8), Row(7), Row(9)));
        var engine = Prepare(Row(7), Row(8), Row(9));
        var trial = CreateTrial(engine);
        var parameters = trial.Parameters;
        var window = trial.Window;
        var plan = new IntradayPlan("TrendPullback", 1, new TimeOnly(10, 0), new TimeOnly(11, 0));
        Trial<EquityParameters>[] incompatible =
        [
            trial with { Key = trial.Key with { PreparationId = "other" } },
            trial with { Seed = 1 },
            trial with { Window = window with { WarmupStartUtc = window.WarmupStartUtc.AddDays(-1) } },
            trial with { Window = window with { StartUtc = window.StartUtc.AddMinutes(1) } },
            trial with { Window = window with { EndExclusiveUtc = window.EndExclusiveUtc.AddMinutes(-1) } },
            trial with { Window = window with { StartUtc = window.StartUtc.ToOffset(TimeSpan.FromHours(-5)) } },
            trial with { Parameters = parameters with { Strategy = _strategy with { LookbackSessions = 1 } } },
            trial with { Parameters = parameters with { Strategy = _strategy with { OpeningMinutes = 15 } } },
            trial with { Parameters = parameters with { Execution = _execution with { FirstSessionOfWeekOnly = true } } },
            trial with { Parameters = parameters with { Plan = plan } }
        ];
        foreach (var item in incompatible)
            Assert.Throws<ArgumentException>(() => engine.Run(item, _full, default));
        Assert.Throws<OperationCanceledException>(() => engine.Run(trial, _full, new CancellationToken(true)));
    }
}
