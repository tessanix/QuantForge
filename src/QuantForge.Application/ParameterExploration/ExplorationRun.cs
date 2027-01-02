using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Backtesting.Exploration;
using QuantForge.Infrastructure.Reporting;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

/// <summary>Le détail change la collecte, jamais l'identité scientifique de l'essai.</summary>
internal sealed class ExplorationRun(WorkerOptions options, ReplayTarget? replay = null)
{
    private readonly long _initialBytes = GC.GetTotalAllocatedBytes(precise: true);
    private readonly WorkerOptions _options = options;
    private BatchExecution? _execution;

    public Stopwatch Clock { get; } = Stopwatch.StartNew();
    public long? Selected => replay?.Ordinal;
    public OutputDetail Detail { get; private set; }

    public OutputRequest Output(string? detail, bool? includeTrace, bool includeSessions)
    {
        if (detail is not null && includeTrace.HasValue)
            throw new InvalidDataException("Choisir detail ou includeTrace dans le plan.");
        Detail = Parse(detail ?? (includeTrace == true ? "Full" : "Summary"));
        if (_options.Detail is { } requested) Detail = Parse(requested);
        return OutputRequest.For(Detail, includeSessions);

        static OutputDetail Parse(string value) => value switch
        {
            "Summary" => OutputDetail.Summary,
            "Trades" => OutputDetail.Trades,
            "Full" => OutputDetail.Full,
            _ => throw new InvalidDataException("Niveau attendu parmi Summary, Trades et Full.")
        };
    }

    public BatchExecution Start(
        string planId,
        long count,
        string command,
        OutputRequest output,
        IEnumerable<QuantForge.Infrastructure.ExperimentFileFingerprint> inputs,
        Action verify
    ) {
        if (replay is not null && (replay.PlanId != planId || replay.Ordinal < 1 || replay.Ordinal > count))
            throw new InvalidDataException("Identité du plan, données, versions ou rang incompatibles avec le rejeu.");
        var plan = new JournalPlan(planId, command, Detail.ToString(), output.IncludeSessions,
            Selected.HasValue ? 1 : count, Fingerprint(inputs));
        return _execution = new BatchExecution(plan, _options, verify);
    }

    public CampaignJob Publish<T>(CampaignJob job, TrialResult<T> result) where T : class =>
        job with
        {
            Detail = Detail.ToString(),
            Transactions = result.Transactions is null ? null : JsonSerializer.SerializeToElement(result.Transactions, Json),
            Replay = replay?.Verify(job)
        };

    public object Diagnostics()
    {
        using var process = Process.GetCurrentProcess();
        return new
        {
            detail = Detail.ToString(), verifiedJob = replay?.Original.Job,
            requestedWorkers = _options.Workers, effectiveWorkers = _execution?.EffectiveWorkers,
            execution = _execution?.Statistics(),
            allocatedBytes = GC.GetTotalAllocatedBytes(precise: true) - _initialBytes,
            peakWorkingSetBytes = process.PeakWorkingSet64
        };
    }

    public Task<ExplorationResult> Execute(string path, string destination, string? expectedCommand = null)
    {
        var document = DefinitionGrid.Open(path);
        if (expectedCommand is not null && document.Adapter.GridCommand != expectedCommand)
            throw new InvalidDataException("Commande incompatible avec la grille.");
        return document.Adapter.Explore(document, destination, this);
    }
}

/// <summary>Relit une campagne locale et vérifie l'unique essai avant toute publication.</summary>
internal sealed record ReplayTarget(
    CampaignRow Original,
    string CampaignSha256,
    string PlanId,
    long Ordinal,
    JsonElement Manifest,
    JsonElement Parameters
) {
    public static Task<ExplorationResult> Run(
        string directory,
        string number,
        string destination,
        CancellationToken cancellation
    ) {
        if (!long.TryParse(number, out var job) || job < 1)
            throw new ArgumentException("Numéro d'essai invalide.");
        var file = Path.Combine(directory, "campaign.json");
        var campaignHash = Hash(file);
        // Énumérer jusqu'au bout pour vérifier les compteurs, même si le candidat est au début.
        var row = CampaignStore.Read(directory).SingleOrDefault(r => r.Job == job);
        if (row is not { Status: "Complete", Metrics: not null, Index: 1 } ||
            !ExplorationRunner.Supports(row.Command))
            throw new InvalidDataException("Sélectionner un essai d'exploration complet.");
        var evidence = JsonSerializer.SerializeToElement(CampaignStore.ReadEvidence(directory, job));
        var manifest = evidence.GetProperty("manifest");
        var parameters = evidence.GetProperty("parameters");
        var trial = parameters.GetProperty("trial");
        var inputs = manifest.GetProperty("inputs").EnumerateArray().ToArray();
        var protocol = inputs.Single(i => i.GetProperty("role").GetString() == "protocol");
        if (manifest.GetProperty("version").GetString() != "qf.plan.v1" ||
            trial.GetProperty("version").GetString() != "qf.trial.v1" ||
            (trial.TryGetProperty("economicId", out var identity) ? identity.GetString() : null) != row.EconomicId ||
            evidence.GetProperty("id").GetString() != row.Id || evidence.GetProperty("command").GetString() != row.Command ||
            evidence.GetProperty("stage").GetString() != row.Stage || evidence.GetProperty("detail").GetString() != row.Detail ||
            protocol.GetProperty("sha256").GetString() != row.ProtocolSha256 ||
            evidence.GetProperty("sourceSha256").GetString() != row.SourceSha256 || Hash(file) != campaignHash)
            throw new InvalidDataException("Justificatifs de l'essai incohérents.");
        CheckOriginalOutput(row, evidence);
        var plan = inputs.Single(i => i.GetProperty("role").GetString() == "plan");
        var path = plan.GetProperty("path").GetString() ?? throw new InvalidDataException("Plan absent.");
        if (Hash(path) != plan.GetProperty("sha256").GetString())
            throw new InvalidDataException("Le plan de la campagne a changé.");
        var ordinal = trial.GetProperty("key").GetProperty("ordinal").GetInt64();
        var target = new ReplayTarget(row, campaignHash, manifest.GetProperty("planId").GetString()!,
            ordinal, manifest, parameters);
        return new ExplorationRun(new WorkerOptions(Detail: "Full", Cancellation: cancellation), target).Execute(path, destination, row.Command);
    }

    private static string Hash(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(input));
    }

    private static void CheckOriginalOutput(CampaignRow row, JsonElement evidence)
    {
        var trace = evidence.GetProperty("trace");
        var trades = evidence.GetProperty("transactions");
        if (row.Detail is not ("Summary" or "Trades" or "Full") ||
            (row.Detail == "Full" ? trace.ValueKind != JsonValueKind.String ||
                Convert.ToHexStringLower(SHA256.HashData(trace.GetBytesFromBase64())) != row.ReportSha256
                : row.ReportSha256 is not null || trace.ValueKind != JsonValueKind.Null))
            throw new InvalidDataException("Trace d'origine incohérente avec le niveau annoncé.");
        if (row.Detail == "Trades")
        {
            if (trades.GetArrayLength() != row.Metrics!.Trades ||
                trades.EnumerateArray().Sum(t => t.GetProperty("netUsd").GetDecimal()) != row.Metrics.NetUsd)
                throw new InvalidDataException("Les transactions d'origine divergent des mesures netUsd.");
        }
        else if (trades.ValueKind != JsonValueKind.Null)
            throw new InvalidDataException("Transactions séparées inattendues.");
    }

    public JsonElement Verify(CampaignJob job)
    {
        if (job.PlanManifest is not { } current || job.Trace is null || job.Results.Count != 1 ||
            job.Id != Original.Id || job.Stage != Original.Stage || job.Command != Original.Command ||
            current.PlanId != PlanId || current.SourceIdentity?.SourceSha256 != Original.SourceSha256 ||
            job.EffectiveConfigSha256 != Original.ConfigSha256 || job.RiskBudgetUsd != Original.RiskBudgetUsd ||
            job.DrawdownLimitEnabled != Original.DrawdownLimitEnabled ||
            !JsonElement.DeepEquals(Manifest.GetProperty("inputs"), JsonSerializer.SerializeToElement(current.Inputs, Json)))
            throw new InvalidDataException("Les entrées ou les versions du rejeu diffèrent de l'original.");
        // Le lot d'un rejeu isolé a une nouvelle identité. Conserver ordinal, paramètres, fenêtre et séries.
        static JsonNode WithoutBatch(JsonElement value)
        {
            var node = JsonNode.Parse(value.GetRawText())!;
            node["trial"]!.AsObject().Remove("batchId");
            return node;
        }
        if (job.Parameters is not { } actual || !JsonNode.DeepEquals(WithoutBatch(Parameters), WithoutBatch(actual)))
            throw new InvalidDataException("Clé, paramètres, série ou fenêtre du rejeu différents.");
        var expected = JsonSerializer.SerializeToElement(Original.Metrics, Json);
        var measured = JsonSerializer.SerializeToElement(job.Results.Single(), Json);
        foreach (var field in expected.EnumerateObject())
            if (!measured.TryGetProperty(field.Name, out var value) || !JsonElement.DeepEquals(field.Value, value))
                throw new InvalidDataException($"Écart de mesure sur {field.Name}.");
        if (!JsonElement.DeepEquals(expected, measured))
            throw new InvalidDataException("Mesures supplémentaires dans le rejeu.");
        if (Original.ReportSha256 is { } hash && Convert.ToHexStringLower(SHA256.HashData(job.Trace)) != hash)
            throw new InvalidDataException("Trace différente de l'original.");
        return JsonSerializer.SerializeToElement(new
        {
            originalJob = Original.Job, CampaignSha256, metricsMatched = true,
            traceChecked = Original.ReportSha256 is not null
        }, Json);
    }
}
