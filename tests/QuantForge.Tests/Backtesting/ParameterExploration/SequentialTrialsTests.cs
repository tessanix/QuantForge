using QuantForge.Backtesting.Exploration;
using Xunit;

namespace QuantForge.Tests;

public sealed class SequentialTrialsTests
{
    private static Trial<int> TrialAt(int index, int value) =>
        new(new(index, "block", $"evaluation-{value}", $"trial-{index}"), value,
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1)), null);

    private sealed class TestEngine : IPreparedBacktest<int, string>
    {
        public string PreparationId => "block";
        public int Calls { get; private set; }

        public TrialResult<string> Run(Trial<int> trial, OutputRequest output, CancellationToken cancellationToken)
        {
            Calls++;
            var result = new TrialResult<string>(trial.Key, TrialStatus.Complete,
                new(1, 0, 0, 0, 0, DrawdownBasis.SessionClose, null, null, null), null, null, null);
            return trial.Parameters switch
            {
                -1 => throw new ArgumentException("Variante invalide."),
                -2 => throw new InvalidDataException("Solde non rapproché."),
                -3 => result with { Key = TrialAt(99, 1).Key },
                -4 => result with { Metrics = null },
                -5 => result with
                {
                    Status = TrialStatus.Incomplete,
                    Metrics = result.Metrics! with { NetUsd = null },
                    Stop = new("Run", "Test", null, false, null, null),
                    Trace = "trace"
                },
                _ => result
            };
        }
    }

    private static IAsyncEnumerable<TrialResult<string>> Run(TestEngine engine, params Trial<int>[] trials) =>
        SequentialTrials.Run(engine, new("plan", "batch", "block", trials), new(false, false));

    [Fact]
    public async Task IsolatesBadParametersWithoutErasingThemOrSkippingTheNextTrial()
    {
        var items = new[] { TrialAt(1, -1), TrialAt(2, 1) };
        var results = Run(new TestEngine(), items);
        items[1] = items[0];
        var rows = await results.ToArrayAsync();
        Assert.Equal(TrialStatus.Failed, rows[0].Status);
        Assert.Equal("Variante invalide.", rows[0].Stop!.Reason);
        Assert.Equal(TrialStatus.Complete, rows[1].Status);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(-3)]
    [InlineData(-4)]
    [InlineData(-5)]
    public async Task RejectsIntegrityFailuresAndUnexpectedResults(int value)
    {
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await Run(new TestEngine(), TrialAt(1, value)).ToArrayAsync());
    }

    [Fact]
    public async Task DuplicateIdentitiesAndCancellationPreventSimulation()
    {
        var engine = new TestEngine();
        var trial = TrialAt(1, 0);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await Run(engine, trial, trial with { Key = trial.Key with { Ordinal = 2 } }).ToArrayAsync());
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await Run(engine, trial).ToArrayAsync(new CancellationToken(true)));
        Assert.Equal(0, engine.Calls);
    }
}
