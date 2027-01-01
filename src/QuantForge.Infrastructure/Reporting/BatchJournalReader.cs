using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace QuantForge.Infrastructure.Reporting;

public sealed partial class BatchJournal
{
    // Même enveloppe que le justificatif v1. Le manifeste ne répète pas l'inventaire à chaque ligne.
    private sealed record Evidence(
        long Job,
        string Id,
        string Stage,
        string Command,
        string[]? Arguments,
        string? Protocol,
        string? PlanLineSha256,
        string? ImportedFrom,
        JsonElement? Parameters,
        string? Error,
        string? Detail,
        JsonElement? Transactions,
        byte[]? Trace,
        JsonElement? Replay,
        string? SourceSha256,
        CampaignPlanManifest Manifest);

    private IEnumerable<CampaignJob> Restore(string directory, BatchIndex index)
    {
        using var file = File.OpenRead(Path.Combine(directory, "evidence.jsonl.gz"));
        using var input = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        ExperimentSourceSnapshot? source = null;
        var position = 0;
        foreach (var row in CampaignStore.Read(directory))
        {
            if (position == index.Trials.Length || input.ReadLine() is not { } line)
                throw new InvalidDataException("Mesures ou justificatifs hors index.");
            var proof = JsonSerializer.Deserialize<Evidence>(line, _json)
                ?? throw new InvalidDataException("Justificatif absent.");
            var link = index.Trials[position++];
            if (proof.Manifest is null || row.Job != link.Job || row.Index != link.Index || proof.Job != row.Job ||
                row.Id != proof.Id || row.Stage != proof.Stage || row.Command != proof.Command ||
                row.Error != proof.Error || row.Detail != proof.Detail || row.SourceSha256 != proof.SourceSha256 ||
                row.ReportSha256 != (proof.Trace is null ? null : Convert.ToHexStringLower(SHA256.HashData(proof.Trace))))
                throw new InvalidDataException($"Ligne incompatible avec le justificatif de l'essai {link.Ordinal}.");

            source = proof.Manifest.SourceIdentity ?? source;
            if (source?.SourceSha256 != row.SourceSha256)
                throw new InvalidDataException("Inventaire de sources absent ou incompatible.");
            var job = new CampaignJob(row.Id, row.Stage, row.Command, row.Metrics is null ? [] : [row.Metrics],
                null, row.Error)
            {
                Arguments = proof.Arguments,
                Protocol = proof.Protocol,
                PlanLineSha256 = proof.PlanLineSha256,
                ImportedFrom = proof.ImportedFrom,
                Parameters = proof.Parameters,
                PlanManifest = proof.Manifest with { SourceIdentity = source },
                EffectiveConfigSha256 = row.ConfigSha256,
                RiskBudgetUsd = row.RiskBudgetUsd,
                DrawdownLimitEnabled = row.DrawdownLimitEnabled,
                Trace = proof.Trace,
                Detail = proof.Detail,
                Transactions = proof.Transactions,
                Replay = proof.Replay
            };
            if (job.EconomicId != row.EconomicId)
                throw new InvalidDataException("Identité économique différente du justificatif.");
            CheckJob(job, index.BatchId, link);
            yield return job;
        }
        if (input.ReadLine() is not null || position != index.Trials.Length)
            throw new InvalidDataException("Nombre de justificatifs incompatible avec l'index.");
    }

    private void CheckJob(CampaignJob job, string batchId, Link link)
    {
        if (job.PlanManifest?.PlanId != _plan.PlanId || job.Command != _plan.Command || job.Detail != _plan.Detail ||
            job.Parameters is not { ValueKind: JsonValueKind.Object } parameters ||
            !parameters.TryGetProperty("trial", out var trial) || trial.ValueKind != JsonValueKind.Object ||
            !trial.TryGetProperty("batchId", out var batch) || batch.GetString() != batchId ||
            !trial.TryGetProperty("key", out var key) || key.ValueKind != JsonValueKind.Object ||
            !key.TryGetProperty("ordinal", out var ordinal) || ordinal.GetInt64() != link.Ordinal ||
            !key.TryGetProperty("trialId", out var id) || id.GetString() != link.TrialId)
            throw new InvalidDataException($"Identité ou ordinal invalide dans le lot au rang {link.Ordinal}.");

        var hasSeries = trial.TryGetProperty("series", out var series) && series.ValueKind != JsonValueKind.Null;
        var success = job.Error is null;
        var metrics = job.Results.SingleOrDefault();
        if (success != (metrics is not null) ||
            job.Trace is not null && (!success || _plan.Detail != "Full") ||
            job.Trace is null && metrics?.Complete == true && _plan.Detail == "Full" ||
            (job.Transactions is not null) != (success && _plan.Detail == "Trades") ||
            job.Transactions is { } trades && trades.GetArrayLength() != metrics?.Trades ||
            hasSeries && (!_plan.IncludeSessions || !success || series.ValueKind != JsonValueKind.Array) ||
            metrics?.Complete == true && _plan.IncludeSessions && (!hasSeries || series.GetArrayLength() != metrics.Sessions))
            throw new InvalidDataException($"Sortie incompatible avec le détail demandé au rang {link.Ordinal}.");
    }
}
