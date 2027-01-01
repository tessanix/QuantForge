using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class PreparedIctBacktestTests
{
    private static readonly Instrument _es = new("ES", "CME", "USD", 0.25m);
    internal static Instrument Es => _es;
    private static readonly DateTimeOffset _anchor = new(2023, 1, 9, 15, 0, 0, TimeSpan.Zero);
    private static readonly IctReplaySettings _settings = new(2200, 100, 10000, 1000, 4, 1, 1,
        new IctRiskLimits(1000, 2000, 0.00001m));
    private static readonly OutputRequest _full = new(true, true);

    internal static IctContextSession[] Sessions() =>
    [
        new(new DateOnly(2023, 1, 6), _anchor.AddDays(-3).AddHours(-16), _anchor.AddDays(-3).AddHours(7),
            _anchor.AddDays(-5), true, true, []),
        new(new DateOnly(2023, 1, 9), _anchor.AddHours(-16), _anchor.AddHours(7), _anchor.AddDays(-1), true, false, [])
    ];

    internal static IEnumerable<Candle> Minutes(bool ambiguous = false)
    {
        // Vendredi haussier. Lundi à 10 h New York, deux pivots descendants puis cassure.
        (decimal Low, decimal High)[] levels = [(100, 101), (99, 100), (99, 100),
            (99.5m, 100.5m), (98, 100.25m), (98, 99), (115, 116)];
        foreach (var session in Sessions())
        for (var start = session.OpenUtc; start < session.CloseUtc; start = start.AddMinutes(1))
        {
            var end = start.AddMinutes(1);
            if (session.EndsWeek)
                yield return new(_es, start, end, end, 100, 300, 99, 299, 1);
            else if (start < _anchor)
                yield return new(_es, start, end, end, 100, 100, 100, 100, 1);
            else if (start < _anchor.AddMinutes(35))
            {
                var (low, high) = levels[(int)(start - _anchor).TotalMinutes / 5];
                yield return new(_es, start, end, end, low, high, low, high, 1);
            }
            else if (ambiguous && start == _anchor.AddMinutes(36))
                yield return new(_es, start, end, end, 116, 200, 90, 116, 1);
            else
                yield return new(_es, start, end, end, 116, 116, 116, 116, 1);
        }
    }

    internal static Trial<IctParameters> TrialFor(PreparedIctBacktest block, bool locked = true) =>
        new(new(1, block.PreparationId, "evaluation", "trial"),
            new(new IctEntryParameters(), _settings with
            {
                RiskLimits = _settings.RiskLimits with { DrawdownLimitEnabled = locked }
            }), block.Window, null);

    [Fact]
    public void RebuildsContextsAndAccountsForEveryTrialWithoutReadingSourceAgain()
    {
        var count = 0;
        IEnumerable<Candle> Read()
        {
            count++;
            foreach (var bar in Minutes()) yield return bar;
        }

        var sessions = Sessions();
        var prepared = new PreparedIctBacktest("test", _es, Read(), sessions, "ESH3", false);
        sessions[1] = sessions[0];
        Assert.Equal(prepared.Window.WarmupStartUtc, prepared.Window.StartUtc);
        foreach (var locked in new[] { true, false, false, true })
        {
            var trial = TrialFor(prepared, locked);
            var direct = new IctReplayEngine(_es, trial.Parameters.Execution);
            foreach (var frame in IctSessionFrames.Prepare(Minutes(), Sessions(), IctCalendarBasis.Hypothetical, "ESH3"))
                direct.Observe(frame);
            var expected = direct.Finish(prepared.Window.EndExclusiveUtc);
            var result = prepared.Run(trial, _full, default);
            Assert.Equal(TrialStatus.Complete, result.Status);
            Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(result.Trace));
            Assert.Equal(locked, result.Metrics!.DrawdownTriggered);
            Assert.Equal(1, result.Metrics.Trades);
            Assert.Equal(1m, result.Metrics.FeesUsd);
            Assert.Equal(-2.25m, result.Metrics.NetUsd);
            Assert.Equal(146, result.Metrics.ScheduledSlots);
            Assert.Equal(new SessionMeasure(new DateOnly(2023, 1, 9), 2200, 2197.75m, 1), result.Series![1]);
            var compact = prepared.Run(trial, new(false, false), default);
            Assert.Equal(result with { Series = null, Trace = null }, compact);
        }
        Assert.Equal(1, count);
    }

    [Fact]
    public void InjectedAtrThresholdCanBlockSignalsWithoutChangingCoverage()
    {
        var block = new PreparedIctBacktest("test", _es, Minutes(), Sessions(), "ESH3", false);
        var trial = TrialFor(block);
        var filtered = trial with { Parameters = trial.Parameters with { Entry = new(MinimumAtrPoints: 1000m) } };
        var first = block.Run(filtered, _full, default);
        var second = block.Run(trial, _full, default);
        Assert.Equal(0, first.Metrics!.Trades);
        Assert.Equal(1, second.Metrics!.Trades);
        Assert.Equal(second.Metrics.ReadySlots, first.Metrics.ReadySlots);
        Assert.Contains(first.Trace!.Decisions, d => d.Refusal == "AtrTooLow");
    }

    [Fact]
    public void AmbiguousMinutePreservesFillReservationAndCompletedSessions()
    {
        var block = new PreparedIctBacktest("test", _es, Minutes(ambiguous: true), Sessions(), "ESH3", false);
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Incomplete, result.Status);
        Assert.Equal("Replay", result.Stop!.Stage);
        Assert.Equal(_anchor.AddMinutes(36), result.Stop.AttemptedAtUtc);
        Assert.Equal(_anchor.AddMinutes(36), result.Stop.LastProcessedUtc);
        Assert.True(result.Stop.AttemptedAtIsEstimated);
        Assert.Equal(new Exposure(0, 1, 1, null, 92.25m), result.Stop.Remaining);
        Assert.Equal("Filled", Assert.Single(result.Trace!.Events).Kind);
        Assert.Single(result.Series!);
        Assert.Null(result.Metrics!.NetUsd);
        Assert.Null(result.Metrics.FeesUsd);
    }

    [Fact]
    public void DelayedParsingFailureKeepsThePrefixAndTheNextSessionBoundary()
    {
        var sessions = Sessions();
        IEnumerable<Candle> FailingSource()
        {
            foreach (var bar in Minutes().TakeWhile(b => b.OpenTimeUtc < sessions[0].CloseUtc))
                yield return bar;
            throw new FormatException("Erreur de lecture tardive.");
        }

        var block = new PreparedIctBacktest("test", _es, FailingSource(), sessions, "ESH3", false);
        var result = block.Run(TrialFor(block), _full, default);
        Assert.Equal(TrialStatus.Incomplete, result.Status);
        Assert.Equal("Frames", result.Stop!.Stage);
        Assert.Equal(sessions[0].CloseUtc, result.Stop.LastProcessedUtc);
        Assert.Equal(sessions[1].OpenUtc, result.Stop.AttemptedAtUtc);
        Assert.Equal("Erreur de lecture tardive.", result.Stop.Reason);
        Assert.Equal(73, result.Metrics!.ScheduledSlots);
    }

    [Fact]
    public void RejectsUnsupportedSettingsAndHonorsCancellation()
    {
        var block = new PreparedIctBacktest("test", _es, Minutes(), Sessions(), "ESH3", false);
        var trial = TrialFor(block);
        var parameters = trial.Parameters;
        foreach (var entry in new IctEntryParameters[]
                 {
                     new(MinimumAtrPoints: -1), new(WickDistanceAtr: 0), new(OppositeWickAtr: 0),
                     new(SmallRewardRatio: 2), new(LargeRewardRatio: 4)
                 })
            Assert.Throws<ArgumentException>(() => (parameters with { Entry = entry }).Validate());
        Assert.Throws<ArgumentException>(() => (parameters with { Execution = _settings with { RiskBudgetUsd = 0 } }).Validate());
        var invalid = trial with { Parameters = parameters with { Execution = _settings with { AllowMissingMinutes = true } } };
        Assert.Throws<ArgumentException>(() => block.Run(invalid, _full, default));
        Assert.Throws<ArgumentException>(() => block.Run(trial with { Seed = 1 }, _full, default));
        Assert.Throws<OperationCanceledException>(() => block.Run(trial, _full, new CancellationToken(true)));
    }
}
