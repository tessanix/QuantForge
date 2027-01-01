using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Core.Market;
using Xunit;
using static QuantForge.Tests.PreparedIctBacktestTests;

namespace QuantForge.Tests;

public sealed class IctSessionReplayTests
{
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "Replay")]
    public void DirectAndPreparedRunsPreserveTraceAndStopWithoutLookingPastAmbiguity(bool ambiguous, string? stage)
    {
        var sessions = Sessions();
        var prepared = new PreparedIctBacktest("test", Es, Minutes(ambiguous), sessions, "ESH3", false);
        var trial = TrialFor(prepared);
        var expected = prepared.Run(trial, OutputRequest.For(OutputDetail.Full), default);
        Assert.Equal(stage, expected.Stop?.Stage);

        IEnumerable<Candle> Source()
        {
            foreach (var minute in Minutes(ambiguous))
            {
                yield return minute;
                if (ambiguous && minute.OpenTimeUtc == expected.Stop!.AttemptedAtUtc)
                    Assert.Fail("Le lecteur a dépassé la minute ambiguë.");
            }
        }

        var (result, stop) = IctReplayEngine.RunSessions(Es, trial.Parameters.Execution, Source(), sessions, "ESH3");
        Assert.Equal(!ambiguous, result.Complete);
        Assert.Equal(expected.Stop, stop);
        Assert.Equal(JsonSerializer.Serialize(expected.Trace), JsonSerializer.Serialize(result));
    }

    [Fact]
    public void DirectReaderFailureAfterSessionEstimatesNextOpenAndDoesNotMaskCancellation()
    {
        var sessions = Sessions();
        var prepared = new PreparedIctBacktest("test", Es, Minutes(), sessions, "ESH3", false);
        var settings = TrialFor(prepared).Parameters.Execution;
        IEnumerable<Candle> FailingSource(Exception error)
        {
            foreach (var bar in Minutes().TakeWhile(b => b.OpenTimeUtc < sessions[0].CloseUtc))
                yield return bar;
            throw error;
        }

        var (result, stop) = IctReplayEngine.RunSessions(Es, settings,
            FailingSource(new JsonException("Lecture interrompue.")), sessions, "ESH3");
        Assert.False(result.Complete);
        Assert.Equal("Frames", stop!.Stage);
        Assert.Equal("Lecture interrompue.", stop.Reason);
        Assert.Equal(sessions[0].CloseUtc, stop.LastProcessedUtc);
        Assert.Equal(sessions[1].OpenUtc, stop.AttemptedAtUtc);
        Assert.True(stop.AttemptedAtIsEstimated);
        var interrupted = new PreparedIctBacktest("test", Es, FailingSource(new JsonException(stop.Reason)),
            sessions, "ESH3", false);
        var replay = interrupted.Run(TrialFor(interrupted), OutputRequest.For(OutputDetail.Full), default);
        Assert.Equal(stop, replay.Stop);
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(replay.Trace));
        Assert.Throws<OperationCanceledException>(() => IctReplayEngine.RunSessions(Es, settings,
            FailingSource(new OperationCanceledException()), sessions, "ESH3"));
    }
}
