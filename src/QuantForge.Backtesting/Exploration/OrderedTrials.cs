using System.Runtime.CompilerServices;

namespace QuantForge.Backtesting.Exploration;

/// <summary>
/// Le moteur préparé et la projection doivent accepter des appels concurrents indépendants.
/// Un emplacement reste occupé jusqu'à la restitution de son résultat dans l'ordre du lot.
/// </summary>
public static class OrderedTrials
{
    public static async IAsyncEnumerable<TResult> Run<TParameters, TReport, TResult>(
        IPreparedBacktest<TParameters, TReport> engine,
        TrialBatch<TParameters> batch,
        OutputRequest output,
        int workers,
        Func<Trial<TParameters>, TrialResult<TReport>, TResult> project,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    ) where TReport : class {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workers);
        cancellationToken.ThrowIfCancellationRequested();
        if (workers == 1 || batch.Trials.Count == 1)
        {
            var index = 0;
            await foreach (var result in SequentialTrials.Run(engine, batch, output, cancellationToken))
            {
                var value = project(batch.Trials[index++], result);
                cancellationToken.ThrowIfCancellationRequested();
                yield return value;
            }
            yield break;
        }

        SequentialTrials.Validate(engine.PreparationId, batch);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = stop.Token;
        var pending = new Queue<Task<TResult>>(Math.Min(workers, batch.Trials.Count));
        var next = 0;
        try
        {
            while (next < batch.Trials.Count || pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                while (next < batch.Trials.Count && pending.Count < workers)
                {
                    var trial = batch.Trials[next++];
                    pending.Enqueue(Task.Run(() => Evaluate(trial), token));
                }

                // Conserver la tête dans la file jusqu'au succès pour observer aussi les erreurs hors ordre.
                var value = await pending.Peek().ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                _ = pending.Dequeue();
                yield return value;
            }
        }
        finally
        {
            if (pending.Count > 0)
            {
                try
                {
                    stop.Cancel();
                }
                finally
                {
                    // Une erreur de simulation ou de projection prime sur l'annulation des autres essais.
                    try { await Task.WhenAll(pending).ConfigureAwait(false); }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                }
            }
        }

        TResult Evaluate(Trial<TParameters> trial)
        {
            try
            {
                var result = SequentialTrials.Execute(engine, trial, output, token);
                return project(trial, result);
            }
            catch
            {
                // Une erreur tardive dans l'ordre du plan peut précéder la fin du premier calcul.
                stop.Cancel();
                throw;
            }
        }
    }
}
