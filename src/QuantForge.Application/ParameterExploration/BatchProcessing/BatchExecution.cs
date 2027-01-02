using System.Diagnostics;
using System.Text.Json;
using QuantForge.Backtesting.Exploration;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Application;

public sealed class ExplorationPaused(string message) : Exception(message);

/// <summary>Un seul coordinateur publie dans l'ordre. Seuls les comptes indépendants sont concurrents.</summary>
internal sealed class BatchExecution : IDisposable
{
    private const long MiB = 1024 * 1024;
    private readonly WorkerOptions _options;
    private readonly JournalPlan _plan;
    private readonly Action _verify;
    private readonly ResultBuffer _buffer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Stopwatch _simulation = new();
    private BatchJournal? _journal;
    private StreamWriter? _attempt;
    private long _total;
    private long _reused;
    private int _written;
    private double _lastProgress;
    private int _workerMiB;
    private bool _finished;

    public int EffectiveWorkers { get; private set; }
    public double SimulationMs => _simulation.Elapsed.TotalMilliseconds;

    public BatchExecution(JournalPlan plan, WorkerOptions options, Action verify)
    {
        _plan = plan;
        _options = options;
        _verify = verify;
    }

    public async Task<CampaignSummary> Write(string destination, IAsyncEnumerable<CampaignJob> jobs)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("La destination de campagne existe déjà.");
        if (_options.Checkpoint is { } directory)
        {
            if (ContainsPath(directory, destination) || ContainsPath(destination, directory))
                throw new ArgumentException("La campagne finale et le journal doivent être dans des dossiers disjoints.");
            _journal = new BatchJournal(directory, _plan);
            var attempts = Directory.CreateDirectory(Path.Combine(directory, "attempts"));
            var number = attempts.EnumerateFiles("*.jsonl").LongCount() + 1;
            var path = Path.Combine(attempts.FullName, $"{number:D8}-{Guid.NewGuid():N}.jsonl");
            _attempt = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                { AutoFlush = true };
            Log("start", new { number, _plan.PlanId, _options.Workers, destination });
        }
        try
        {
            var summary = await CampaignStore.WriteNew(destination, jobs);
            Log("published", summary);
            return summary;
        }
        catch (Exception error)
        {
            Log(error is ExplorationPaused or OperationCanceledException ? "paused" : "failed", error.Message);
            throw;
        }
    }

    private static bool ContainsPath(string parent, string child)
    {
        var relative = Path.GetRelativePath(parent, child);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private void Log(string stage, object detail) =>
        _attempt?.WriteLine(JsonSerializer.Serialize(new { atUtc = DateTimeOffset.UtcNow, stage, detail }));

    // Admission par réservations, pas de limite imposée au GC. Les blocs partagés restent résidents.
    private int Capacity(int count, bool reading = false)
    {
        var full = _plan.Detail == "Full";
        _workerMiB = _plan.Command switch
        {
            "explore-ichimoku" => full ? 128 : 64,
            "explore-ict" => full ? 64 : 32,
            _ => full ? 32 : 16
        };
        var requested = Math.Min(Math.Min(_options.Workers, Environment.ProcessorCount), count);
        var available = (long)(_options.MemoryMiB - _options.BufferMiB) * MiB;
        var shared = Math.Max(32 * MiB, GC.GetTotalMemory(false));
        if (available - shared < requested * _workerMiB * MiB)
            shared = Math.Max(32 * MiB, GC.GetTotalMemory(true));
        var slots = (available - shared) / (_workerMiB * MiB);
        if (slots < 1)
            throw new InvalidOperationException("Budget insuffisant pour le bloc partagé, le tampon et un travailleur.");
        var workers = (int)Math.Min(slots, requested);
        if (!reading) EffectiveWorkers = Math.Max(EffectiveWorkers, workers);
        return workers;
    }

    public async IAsyncEnumerable<CampaignJob> Run<TParameters, TReport>(
        IPreparedBacktest<TParameters, TReport> engine,
        TrialBatch<TParameters> batch,
        OutputRequest output,
        Func<Trial<TParameters>, TrialResult<TReport>, CampaignJob> project
    ) where TReport : class {
        var token = _options.Cancellation;
        token.ThrowIfCancellationRequested();
        var first = batch.Trials[0].Key.Ordinal;
        var descriptor = new JournalBatch(batch.BatchId, first, batch.Trials.Select(t => t.Key.TrialId).ToArray());
        var reused = _journal?.Contains(descriptor) == true;
        if (reused) Capacity(1, reading: true);
        if (_journal is null)
        {
            await foreach (var job in Simulate()) yield return job;
        }
        else
        {
            if (!reused)
            {
                await _journal.Publish(descriptor, Simulate());
                _written++;
            }
            foreach (var job in _journal.Read(descriptor))
            {
                token.ThrowIfCancellationRequested();
                if (!_options.PauseAfter.HasValue) yield return job;
            }
        }

        _total += batch.Trials.Count;
        if (reused) _reused += batch.Trials.Count;
        Log(reused ? "reused" : "computed", new { batch.BatchId, first, count = batch.Trials.Count });
        Progress();
        if (_written == _options.PauseAfter)
            throw new ExplorationPaused($"Pause après {_written} nouveaux lots. {_total}/{_plan.Count} essais vérifiés.");

        async IAsyncEnumerable<CampaignJob> Simulate()
        {
            var workers = Capacity(batch.Trials.Count);
            var slotBytes = _options.BufferMiB * MiB / workers;
            var index = 0;
            _simulation.Start();
            try
            {
                await foreach (var pending in OrderedTrials.Run(engine, batch, output, workers,
                                   (trial, result) => _buffer.Hold(project(trial, result), slotBytes), token))
                {
                    _simulation.Stop();
                    var job = ResultBuffer.Take(pending);
                    var key = job.Parameters!.Value.GetProperty("trial").GetProperty("key");
                    if (key.GetProperty("ordinal").GetInt64() != first + index ||
                        key.GetProperty("trialId").GetString() != descriptor.TrialIds[index++])
                        throw new InvalidDataException("Projection incompatible avec l'ordre du plan.");
                    yield return job;
                    _simulation.Start();
                }
            }
            finally { _simulation.Stop(); }
            token.ThrowIfCancellationRequested();
            if (index != batch.Trials.Count) throw new InvalidDataException("Lot incomplet.");
            if (_journal is not null) _verify();
        }
    }

    public void Complete()
    {
        _options.Cancellation.ThrowIfCancellationRequested();
        if (_total != _plan.Count) throw new InvalidDataException("Couverture du plan incomplète.");
        _verify();
        _options.Cancellation.ThrowIfCancellationRequested();
        _journal?.Complete();
        _finished = true;
        if (_options.PauseAfter.HasValue)
            throw new ExplorationPaused("Tous les lots sont vérifiés. Relancer sans --pause-after pour publier la campagne.");
    }

    private void Progress()
    {
        if (!_options.Progress) return;
        var elapsed = _clock.Elapsed.TotalSeconds;
        if (_lastProgress > 0 && elapsed - _lastProgress < 1 && _total != _plan.Count) return;
        _lastProgress = elapsed;
        var rate = (_total - _reused) / Math.Max(elapsed, 0.001);
        var remaining = rate > 0 ? $"{(_plan.Count - _total) / rate:F1} s" : "indéterminé";
        _options.ReportProgress?.Invoke($"{_total}/{_plan.Count} essais dont {_reused} repris, {rate:F1} essais/s, reste estimé {remaining}.");
    }

    public object Statistics() => new
    {
        planned = _plan.Count, processed = _total, computed = _total - _reused, reused = _reused,
        publishedBatches = _written, complete = _finished, _options.MemoryMiB, _options.BufferMiB,
        workerMiB = _workerMiB, spilledResults = _buffer.Spills
    };

    public void Dispose()
    {
        _attempt?.Dispose();
        _journal?.Dispose();
        _buffer.Dispose();
    }
}
