using QuantForge.Backtesting.Exploration;
using Xunit;

namespace QuantForge.Tests;

public sealed class OrderedTrialsTests
{
    private static readonly OutputRequest _summary = OutputRequest.For(OutputDetail.Summary);
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(15);

    private static TrialBatch<int> Batch(params int[] values) =>
        new("plan", "batch", "sample", values.Select((value, i) => new Trial<int>(
            new(101 + i, "sample", $"evaluation-{i}", $"trial-{i}"), value,
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1)), null)).ToArray());

    private sealed class Engine(Action<int, CancellationToken>? observe = null) : IPreparedBacktest<int, string>
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        public string PreparationId => "sample";

        public TrialResult<string> Run(Trial<int> trial, OutputRequest output, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            observe?.Invoke(trial.Parameters, cancellationToken);
            if (trial.Parameters == -1) throw new ArgumentException("Variante refusée.");
            var result = new TrialResult<string>(trial.Key, TrialStatus.Complete,
                new(1, 0, 0, 0, 0, DrawdownBasis.SessionClose, null, null, null), null, null,
                output.IncludeTrace ? $"trace-{trial.Parameters}" : null);
            return trial.Parameters switch
            {
                -2 => result with { Key = trial.Key with { TrialId = "unexpected" } },
                -3 => result with { Metrics = null },
                _ => result
            };
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(16)]
    public async Task ResultsAndRejectedTrialsMatchTheSequentialReference(int workers)
    {
        var batch = Batch(5, -1, 9, 2, 1);
        var output = OutputRequest.For(OutputDetail.Full);
        var expected = await SequentialTrials.Run(new Engine(), batch, output).ToArrayAsync();
        var actual = await OrderedTrials.Run(new Engine(), batch, output, workers, (trial, result) =>
        {
            Assert.Equal(trial.Key, result.Key);
            return result;
        }).ToArrayAsync();
        Assert.Equal(expected, actual);
        Assert.Equal(TrialStatus.Failed, actual[1].Status);
    }

    [Fact]
    public async Task FinishedProjectionsOccupySlotsUntilConsumedInOrder()
    {
        using var second = new ManualResetEventSlim();
        var engine = new Engine();
        var results = OrderedTrials.Run(engine, Batch(1, 2, 3, 4), _summary, 2, (trial, _) =>
        {
            if (trial.Parameters == 1) Assert.True(second.Wait(_timeout));
            if (trial.Parameters == 2) second.Set();
            return trial.Parameters;
        });
        await using var cursor = results.GetAsyncEnumerator();
        Assert.True(await cursor.MoveNextAsync());
        Assert.Equal(1, cursor.Current);
        Assert.Equal(2, engine.Calls);
        var rest = new List<int>();
        while (await cursor.MoveNextAsync()) rest.Add(cursor.Current);
        Assert.Equal(new[] { 2, 3, 4 }, rest);
    }

    [Fact]
    public async Task ThirdTrialCanStartBeforeSecondCompletes()
    {
        using var third = new ManualResetEventSlim();
        var engine = new Engine((value, token) =>
        {
            if (value == 2) Assert.True(third.Wait(_timeout, token));
            if (value == 3) third.Set();
        });
        var values = await OrderedTrials.Run(engine, Batch(1, 2, 3), _summary, 2,
            (trial, _) => trial.Parameters).ToArrayAsync();
        Assert.Equal(new[] { 1, 2, 3 }, values);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbandonmentAndCancellationDrainTheRunningWorker(bool cancel)
    {
        using var source = new CancellationTokenSource();
        using var started = new ManualResetEventSlim();
        var stopped = false;
        var engine = new Engine((value, token) =>
        {
            if (value == 1) Assert.True(started.Wait(_timeout, token));
            if (value != 2) return;
            started.Set();
            try { WaitForCancellation(token); }
            finally { stopped = true; }
        });
        var results = OrderedTrials.Run(engine, Batch(1, 2, 3), _summary, 2, (trial, _) => trial.Parameters);
        await using (var cursor = results.GetAsyncEnumerator(source.Token))
        {
            Assert.True(await cursor.MoveNextAsync());
            if (cancel)
            {
                source.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await cursor.MoveNextAsync());
            }
        }
        Assert.True(stopped);
        Assert.Equal(2, engine.Calls);
    }

    private static void WaitForCancellation(CancellationToken token)
    {
        using var blocked = new ManualResetEventSlim();
        if (!blocked.Wait(_timeout, token)) throw new TimeoutException("Annulation non reçue.");
    }

    [Fact]
    public async Task LaterProjectionFailureCancelsEarlierWorkAndPropagatesItsCause()
    {
        using var first = new ManualResetEventSlim();
        var drained = false;
        var engine = new Engine((value, token) =>
        {
            if (value != 1) return;
            first.Set();
            try { WaitForCancellation(token); }
            finally { drained = true; }
        });
        var results = OrderedTrials.Run(engine, Batch(1, 2, 3), _summary, 2, (trial, _) =>
        {
            Assert.True(first.Wait(_timeout));
            if (trial.Parameters == 2) throw new ArgumentException("Projection impossible.");
            return trial.Parameters;
        });
        var error = await Assert.ThrowsAsync<ArgumentException>(async () => await results.ToArrayAsync());
        Assert.Equal("Projection impossible.", error.Message);
        Assert.True(drained);
        Assert.Equal(2, engine.Calls);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(-3)]
    public async Task InvalidResultsAbortTheWholeBatch(int invalid)
    {
        var results = OrderedTrials.Run(new Engine(), Batch(1, invalid, 3), _summary, 2, (_, result) => result);
        await Assert.ThrowsAsync<InvalidDataException>(async () => await results.ToArrayAsync());
    }

    [Fact]
    public async Task InvalidBatchesWorkerCountsAndPreCancellationPreventAnySimulation()
    {
        var engine = new Engine();
        var batch = Batch(1, 2);
        var repeated = new TrialBatch<int>("plan", "batch", "sample", [batch.Trials[0], batch.Trials[0]]);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await OrderedTrials.Run(engine, repeated, _summary, 2, (_, result) => result).ToArrayAsync());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await OrderedTrials.Run(engine, batch, _summary, 0, (_, result) => result).ToArrayAsync());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await OrderedTrials.Run(engine, batch, _summary, 2, (_, result) => result).ToArrayAsync(new CancellationToken(true)));
        Assert.Equal(0, engine.Calls);
    }
}
