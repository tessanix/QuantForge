using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace QuantForge.Infrastructure.Reporting;

/// <summary>Une commande peut produire plusieurs variantes. Job et Index sont les clés locales, à partir de 1.</summary>
public sealed record CampaignRow(
    long Job,
    int Index,
    string Id,
    string Stage,
    string Command,
    string Status,
    ReportMetrics? Metrics,
    string? Error,
    string? ConfigSha256,
    string? ReportSha256,
    string? ProtocolSha256,
    string? SourceSha256,
    decimal? RiskBudgetUsd,
    bool? DrawdownLimitEnabled
) {
    public string? Detail { get; init; }
    public long? VerifiedJob { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EconomicId { get; init; }
}

public sealed record CampaignSummary(
    string Version,
    string Name,
    long Jobs,
    long Rows,
    long Complete,
    long NoTrades,
    long Incomplete,
    long Failed,
    string RowsSha256,
    string EvidenceSha256);

/// <summary>Le plan porte les entrées communes. Les paramètres effectifs sont propres à chaque essai.</summary>
public sealed record CampaignPlanManifest(
    string PlanId,
    IReadOnlyList<ExperimentFileFingerprint> Inputs,
    ExperimentSourceSnapshot? SourceIdentity)
{
    public string Version => "qf.plan.v1";
}

/// <summary>Le producteur fournit un essai à la fois, sans dépendance à un moteur particulier.</summary>
public sealed record CampaignJob(
    string Id,
    string Stage,
    string Command,
    IReadOnlyList<ReportMetrics> Results,
    ExperimentManifestDocument? Manifest,
    string? Error = null
) {
    public string[]? Arguments { get; init; }
    public string? Protocol { get; init; }
    public string? PlanLineSha256 { get; init; }
    public CampaignPlanManifest? PlanManifest { get; init; }
    public string? EffectiveConfigSha256 { get; init; }
    public string? ImportedFrom { get; init; }
    public JsonElement? Parameters { get; init; }
    public decimal? RiskBudgetUsd { get; init; }
    public bool? DrawdownLimitEnabled { get; init; }
    public byte[]? Trace { get; init; }
    public string? Detail { get; init; }
    public JsonElement? Transactions { get; init; }
    public JsonElement? Replay { get; init; }

    internal string? EconomicId => PlanManifest is not null && Parameters is { ValueKind: JsonValueKind.Object } parameters &&
        parameters.TryGetProperty("trial", out var trial) && trial.ValueKind == JsonValueKind.Object &&
        trial.TryGetProperty("economicId", out var identity) ? identity.GetString() : null;
}

/// <summary>Publication par renommage après fermeture des flux. Les campagnes existantes restent immuables.</summary>
public static class CampaignStore
{
    private const string Version = "qf.campaign.v1";
    private const string RowsFile = "runs.jsonl.gz";
    private const string EvidenceFile = "evidence.jsonl.gz";
    private const int PreviewLimit = 500;
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true
    };

    public static async Task<CampaignSummary> WriteNew(string directory, IAsyncEnumerable<CampaignJob> jobs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var target = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)));
        if (target.Exists || File.Exists(target.FullName))
            throw new IOException("La destination de campagne existe déjà.");
        await using var iterator = jobs.GetAsyncEnumerator();
        if (!await iterator.MoveNextAsync()) throw new InvalidDataException("Campagne vide.");
        var temp = target.FullName + ".partial-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temp);
        var preview = new List<CampaignRow>(PreviewLimit);
        long job = 0, rows = 0, complete = 0, noTrades = 0, failed = 0;
        ExperimentSourceSnapshot? lastSource = null;
        using (var runs = OpenWriter(temp, RowsFile))
        using (var evidence = OpenWriter(temp, EvidenceFile))
        {
            do
            {
                var item = iterator.Current;
                if ((item.Error is null) != (item.Results.Count > 0))
                    throw new InvalidDataException("Un essai doit fournir des mesures ou une erreur.");
                job++;
                var manifest = item.Manifest;
                var plan = item.PlanManifest;
                if (manifest is not null && plan is not null)
                    throw new InvalidDataException("Un seul manifeste par essai est autorisé.");
                var source = manifest?.SourceIdentity ?? plan?.SourceIdentity;
                // Une seule copie de l'inventaire des sources par série de commandes de même empreinte.
                var includeSource = source is not null && (source.SourceSha256 != lastSource?.SourceSha256 ||
                    source.Protocol != lastSource.Protocol || source.WorkspaceRoot != lastSource.WorkspaceRoot);
                object? document = manifest;
                if (plan is not null) document = includeSource ? plan : plan with { SourceIdentity = null };
                else if (manifest is not null && !includeSource) document = manifest with { SourceIdentity = null };
                evidence.WriteLine(JsonSerializer.Serialize(new
                {
                    job, item.Id, item.Stage, item.Command, item.Arguments, item.Protocol, item.PlanLineSha256, item.ImportedFrom,
                    item.Parameters, item.Error, item.Detail, item.Transactions, item.Trace, item.Replay,
                    sourceSha256 = source?.SourceSha256,
                    manifest = document
                }, _json));
                lastSource = source;
                var inputs = manifest?.Inputs ?? plan?.Inputs;
                var configHash = item.EffectiveConfigSha256 ?? inputs?.FirstOrDefault(i => i.Role == "config")?.Sha256;
                var reportHash = manifest?.ReportSha256;
                if (plan is not null && item.Trace is not null)
                    reportHash = Convert.ToHexStringLower(SHA256.HashData(item.Trace));
                var protocol = inputs?.FirstOrDefault(i => i.Role == "protocol");
                for (var i = 0; i < Math.Max(1, item.Results.Count); i++)
                {
                    var metrics = item.Error is null ? item.Results[i] : null;
                    var status = metrics is null ? "Failed" : metrics.Complete ? "Complete" : "Incomplete";
                    var row = new CampaignRow(job, i + 1, item.Id, item.Stage, item.Command, status,
                        metrics, item.Error, configHash, reportHash, protocol?.Sha256,
                        source?.SourceSha256, item.RiskBudgetUsd, item.DrawdownLimitEnabled)
                    {
                        Detail = item.Detail,
                        EconomicId = item.EconomicId,
                        VerifiedJob = item.Replay?.GetProperty("originalJob").GetInt64()
                    };
                    runs.WriteLine(JsonSerializer.Serialize(row, _json));
                    if (preview.Count < PreviewLimit) preview.Add(row);
                    rows++;
                    if (metrics is null) failed++;
                    else if (metrics.Complete)
                    {
                        complete++;
                        if (metrics.Trades == 0) noTrades++;
                    }
                }
            } while (await iterator.MoveNextAsync());
        }
        var summary = new CampaignSummary(Version, target.Name, job, rows, complete, noTrades,
            rows - complete - failed, failed, Hash(temp, RowsFile), Hash(temp, EvidenceFile));
        File.WriteAllText(Path.Combine(temp, "index.html"), CampaignHtml.Render(summary, preview));
        File.WriteAllText(Path.Combine(temp, "campaign.json"),
            JsonSerializer.Serialize(summary, new JsonSerializerOptions(_json) { WriteIndented = true }));
        await PublishDirectory(temp, target.FullName);
        return summary;
    }

    // Sous Windows, un lecteur peut retenir brièvement un fichier du dossier terminé.
    // Réessayer uniquement le renommage, sans recalcul ni remplacement de la cible.
    internal static async Task PublishDirectory(string source, string destination)
    {
        const int MaxRetries = 5;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception error) when (OperatingSystem.IsWindows() && attempt < MaxRetries &&
                error is IOException or UnauthorizedAccessException &&
                (uint)error.HResult is 0x80070005 or 0x80070020 or 0x80070021 &&
                Directory.Exists(source) && !Path.Exists(destination))
            {
                await Task.Delay(25 << attempt);
            }
        }
    }

    private static StreamWriter OpenWriter(string directory, string name)
    {
        var file = new FileStream(Path.Combine(directory, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        return new StreamWriter(new GZipStream(file, CompressionLevel.Fastest), new UTF8Encoding(false), 65536);
    }

    private static string Hash(string directory, string name)
    {
        using var stream = File.OpenRead(Path.Combine(directory, name));
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static CampaignSummary Verify(string directory)
    {
        var summary = JsonSerializer.Deserialize<CampaignSummary>(
            File.ReadAllText(Path.Combine(directory, "campaign.json")), _json);
        if (summary is null || summary.Version != Version ||
            Hash(directory, RowsFile) != summary.RowsSha256 || Hash(directory, EvidenceFile) != summary.EvidenceSha256)
            throw new InvalidDataException("Version ou empreinte de campagne incorrecte.");
        return summary;
    }

    /// <summary>Restitue les pièces d'un essai, y compris l'inventaire partagé avec le précédent.</summary>
    public static JsonObject ReadEvidence(string directory, long job)
    {
        var summary = Verify(directory);
        if (job <= 0 || job > summary.Jobs) throw new ArgumentOutOfRangeException(nameof(job));
        using var file = File.OpenRead(Path.Combine(directory, EvidenceFile));
        using var input = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        JsonNode? source = null;
        for (long number = 1; number <= job; number++)
        {
            if (input.ReadLine() is not { } line || JsonNode.Parse(line) is not JsonObject record ||
                record["job"]?.GetValue<long>() != number)
                throw new InvalidDataException("Justificatifs absents ou désordonnés.");
            var manifest = record["manifest"];
            var hash = record["sourceSha256"]?.GetValue<string>();
            source = hash is null ? null : manifest?["sourceIdentity"] ?? source;
            if (source?["sourceSha256"]?.GetValue<string>() != hash)
                throw new InvalidDataException("Inventaire des sources manquant.");
            if (number == job)
            {
                if (manifest is not null && source is not null && manifest["sourceIdentity"] is null)
                    manifest["sourceIdentity"] = source.DeepClone();
                return record;
            }
        }
        throw new InvalidDataException("Essai absent.");
    }

    /// <summary>Rapproche les expériences individuelles et leurs justificatifs sans décompresser les traces des grilles.</summary>
    public static IEnumerable<(CampaignRow Row, string? ManifestStage)> ReadWithExperimentStages(string directory)
    {
        using var stages = ExperimentStages(directory).GetEnumerator();
        long position = 0;
        foreach (var row in Read(directory))
        {
            if (row.Detail is not null || row.Status == "Failed")
            {
                yield return (row, null);
                continue;
            }
            // Plusieurs variantes peuvent correspondre à un seul justificatif.
            while (position < row.Job)
            {
                if (!stages.MoveNext()) throw new InvalidDataException("Justificatif absent.");
                position++;
            }
            yield return (row, stages.Current);
        }
    }

    private static IEnumerable<string?> ExperimentStages(string directory)
    {
        using var file = File.OpenRead(Path.Combine(directory, EvidenceFile));
        using var input = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        long number = 0;
        while (input.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var proof = document.RootElement;
            if (proof.GetProperty("job").GetInt64() != ++number)
                throw new InvalidDataException("Justificatifs désordonnés.");
            yield return proof.TryGetProperty("manifest", out var manifest) && manifest.ValueKind == JsonValueKind.Object &&
                manifest.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object &&
                metadata.TryGetProperty("stage", out var stage) ? stage.GetString() : null;
        }
    }

    public static IEnumerable<CampaignRow> Read(string directory)
    {
        var summary = Verify(directory);
        using var file = File.OpenRead(Path.Combine(directory, RowsFile));
        using var input = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        long count = 0, jobs = 0, complete = 0, noTrades = 0, failed = 0, incomplete = 0;
        var index = 0;
        while (input.ReadLine() is { } line)
        {
            var row = JsonSerializer.Deserialize<CampaignRow>(line, _json)
                ?? throw new InvalidDataException("Mesures absentes.");
            if (row.Job == jobs + 1)
            {
                jobs++;
                index = 0;
            }
            if (jobs == 0 || row.Job != jobs || row.Index != ++index)
                throw new InvalidDataException("Numérotation des résultats incohérente.");
            switch (row)
            {
                case { Status: "Complete", Error: null, Metrics: { Complete: true } metrics }:
                    complete++;
                    if (metrics.Trades == 0) noTrades++;
                    break;
                case { Status: "Incomplete", Error: null, Metrics.Complete: false }:
                    incomplete++;
                    break;
                case { Status: "Failed", Error: not null, Metrics: null }:
                    failed++;
                    break;
                default:
                    throw new InvalidDataException("État du résultat incohérent.");
            }
            count++;
            yield return row;
        }
        if (count != summary.Rows || jobs != summary.Jobs || complete != summary.Complete ||
            noTrades != summary.NoTrades || incomplete != summary.Incomplete || failed != summary.Failed)
            throw new InvalidDataException("Décompte de campagne incohérent.");
    }
}
