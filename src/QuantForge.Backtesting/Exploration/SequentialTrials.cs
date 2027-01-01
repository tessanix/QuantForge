using System.Runtime.CompilerServices;

namespace QuantForge.Backtesting.Exploration;

/// <summary>Exécute un lot homogène dans l'ordre du plan. Toute incohérence d'identité invalide le lot.</summary>
public static class SequentialTrials
{
    public static async IAsyncEnumerable<TrialResult<TReport>> Run<TParameters, TReport>(
        IPreparedBacktest<TParameters, TReport> engine,
        TrialBatch<TParameters> batch,
        OutputRequest output,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    ) where TReport : class {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(engine.PreparationId, batch);
        // Une seule cession par lot. La simulation d'un portefeuille reste synchrone.
        await Task.Yield();
        foreach (var trial in batch.Trials)
            yield return Execute(engine, trial, output, cancellationToken);
    }

    internal static void Validate<TParameters>(string preparationId, TrialBatch<TParameters> batch)
    {
        if (string.IsNullOrWhiteSpace(batch.PlanId) || string.IsNullOrWhiteSpace(batch.BatchId) ||
            string.IsNullOrWhiteSpace(batch.PreparationId) || batch.PreparationId != preparationId ||
            batch.Trials.Count == 0)
            throw new InvalidDataException("Lot vide ou préparation incompatible.");

        long previous = 0;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var trial in batch.Trials)
        {
            var key = trial.Key;
            if (key.PreparationId != batch.PreparationId || key.Ordinal <= previous ||
                string.IsNullOrWhiteSpace(key.EvaluationId) || string.IsNullOrWhiteSpace(key.TrialId) ||
                !ids.Add(key.TrialId))
                throw new InvalidDataException("Clé d'essai absente, incompatible, dupliquée ou hors ordre.");
            previous = key.Ordinal;
        }
    }

    internal static TrialResult<TReport> Execute<TParameters, TReport>(
        IPreparedBacktest<TParameters, TReport> engine,
        Trial<TParameters> trial,
        OutputRequest output,
        CancellationToken cancellationToken
    ) where TReport : class {
        cancellationToken.ThrowIfCancellationRequested();
        TrialResult<TReport> result;
        try
        {
            result = engine.Run(trial, output, cancellationToken);
        }
        // Une variante invalide est traçable. Une rupture d'intégrité interrompt la publication.
        catch (ArgumentException error)
        {
            result = new(trial.Key, TrialStatus.Failed, null,
                new("Run", error.Message, null, false, null, null), null, null);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (result.Key != trial.Key || !IsConsistent(result, output))
            throw new InvalidDataException("Résultat incompatible avec l'essai attendu.");
        return result;
    }

    private static bool IsConsistent<TReport>(TrialResult<TReport> result, OutputRequest output) where TReport : class
    {
        if ((!output.IncludeTrace && result.Trace is not null) || (!output.IncludeSessions && result.Series is not null))
            return false;
        if (result.Status == TrialStatus.Failed)
            return result is { Metrics: null, Series: null, Trace: null, Transactions: null, Stop: not null };
        if (output.IncludeTrades != (result.Transactions is not null)) return false;
        if (result.Transactions is { } trades &&
            (trades.Count != result.Metrics?.Trades ||
             result.Metrics.NetUsd is { } net && trades.Sum(t => t.NetUsd) != net ||
             result.Metrics.FeesUsd is { } fees && (trades.Any(t => t.FeesUsd is null) || trades.Sum(t => t.FeesUsd) != fees)))
            return false;
        if (result.Status == TrialStatus.Incomplete)
            return result is { Metrics.NetUsd: null, Stop: not null };
        return result is { Status: TrialStatus.Complete, Metrics.NetUsd: not null, Stop: null } &&
               output.IncludeTrace == (result.Trace is not null) &&
               output.IncludeSessions == (result.Series is not null) &&
               (result.Series is null || result.Series.Count == result.Metrics.Sessions);
    }
}
