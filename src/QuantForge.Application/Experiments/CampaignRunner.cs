using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Application;

public static class CampaignRunner
{
    private sealed record DefinitionEntry(string Id, string Definition, bool KeepTrace = false);

    private const string ManifestSuffix = ".manifest.json";
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static bool IsExperimentError(Exception error) => error is InvalidOperationException or
        TimeZoneNotFoundException or JsonException or IOException or UnauthorizedAccessException or
        ArgumentException or FormatException or OverflowException or HttpRequestException or
        InvalidDataException or TaskCanceledException or KeyNotFoundException;

    private static bool ValidStage(string stage) => stage is "Synthetic" or "Historical" or "Unspecified";

    public static Task<CampaignSummary> RunAsync(string planPath, string destination) =>
        CampaignStore.WriteNew(destination, RunPlan(planPath));

    public static Task<CampaignSummary> ImportAsync(string directory, string destination, string stage = "Unspecified") =>
        ImportAsync(directory, destination, stage, null);

    public static Task<CampaignSummary> ImportAsync(
        string directory,
        string destination,
        string stage,
        Action<string>? warning
    ) {
        return CampaignStore.WriteNew(destination, Import(directory, stage, warning));
    }

    private static async IAsyncEnumerable<CampaignJob> RunPlan(string path)
    {
        long number = 0;
        await foreach (var line in File.ReadLinesAsync(path))
        {
            number++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            DefinitionEntry? entry = null;
            LoadedDefinition? loaded = null;
            CampaignJob job;
            try
            {
                using var document = JsonDocument.Parse(line, new JsonDocumentOptions { AllowDuplicateProperties = false });
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("arguments", out _))
                    throw new InvalidDataException("Les arguments positionnels sont refusés. Fournir le champ 'definition'.");
                entry = root.Deserialize<DefinitionEntry>(_json);
                if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Definition))
                    throw new InvalidDataException("Identifiant ou chemin de définition invalide.");
                loaded = ExperimentDefinition.Read(entry.Definition);
                var result = ExperimentRunner.RunDefinition(loaded);
                job = Project(entry.Id, loaded.Definition.Stage, result.Manifest, result.Bytes) with
                {
                    Arguments = loaded.Request.EvidenceArguments(),
                    Protocol = loaded.Definition.Protocol,
                    Trace = entry.KeepTrace ? result.Bytes : null
                };
            }
            catch (Exception error) when (IsExperimentError(error))
            {
                var id = string.IsNullOrWhiteSpace(entry?.Id) ? $"line-{number}" : entry.Id;
                job = new(id, loaded?.Definition.Stage ?? "Unspecified", loaded?.Request.Command ?? "invalid",
                    [], null, $"Ligne {number} — {error.Message}");
            }
            yield return job with { PlanLineSha256 = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(line))) };
        }
    }

    private static async IAsyncEnumerable<CampaignJob> Import(string directory, string stage, Action<string>? warning)
    {
        if (!ValidStage(stage)) throw new ArgumentException("Nature de la campagne inconnue.");
        var index = new ImportParameterIndex(warning);
        foreach (var path in Directory.EnumerateFiles(directory, "*" + ManifestSuffix).Order(StringComparer.Ordinal))
        {
            var id = Path.GetFileName(path)[..^ManifestSuffix.Length];
            var reportPath = Path.Combine(directory, id + ".json");
            CampaignJob job;
            ExperimentManifestDocument? manifest = null;
            var effectiveStage = "Unspecified";
            try
            {
                var json = await File.ReadAllTextAsync(path);
                manifest = JsonSerializer.Deserialize<ExperimentManifestDocument>(json, _json);
                if (manifest is null || manifest.Version != "qf.experiment.v1" ||
                    string.IsNullOrWhiteSpace(manifest.Experiment) || manifest.Inputs is not { Count: > 0 } ||
                    manifest.Inputs.Any(i => i is null || string.IsNullOrWhiteSpace(i.Role) ||
                        string.IsNullOrWhiteSpace(i.Path) || i.Length < 0 || !IsHash(i.Sha256)) ||
                    manifest.Inputs.Select(i => i.Role).Distinct(StringComparer.Ordinal).Count() != manifest.Inputs.Count ||
                    !manifest.Inputs.Any(i => i.Role == "config") ||
                    manifest.SourceIdentity is { } source && !IsHash(source.SourceSha256))
                    throw new InvalidDataException("Manifeste d'expérience incompatible.");
                var recorded = manifest.Metadata is { } metadata && metadata.TryGetValue("stage", out var value)
                    ? value ?? throw new InvalidDataException("Nature du manifeste absente.")
                    : null;
                effectiveStage = ResolveStage(manifest.Experiment, recorded, stage);
                var bytes = await File.ReadAllBytesAsync(reportPath);
                if (!Matches(bytes, manifest.ReportLength, manifest.ReportSha256))
                    throw new InvalidDataException("Longueur ou empreinte du rapport incorrecte.");
                job = Project(id, effectiveStage, manifest, bytes, index);
            }
            catch (Exception error) when (IsExperimentError(error))
            {
                job = new(id, effectiveStage, manifest?.Experiment ?? "invalid", [], null, error.Message);
            }
            yield return job with { ImportedFrom = Path.GetFullPath(reportPath) };
        }
    }

    // Les anciens manifestes ne portaient pas tous de nature. Seule la séance ORB est intrinsèquement synthétique.
    private static string ResolveStage(string command, string? recorded, string requested)
    {
        if (recorded is not null && !ValidStage(recorded))
            throw new InvalidDataException("Nature du manifeste inconnue.");
        if (command == "simulate")
        {
            if (recorded == "Historical")
                throw new InvalidDataException("La séance ORB exige des données synthétiques.");
            recorded = "Synthetic";
        }
        if (recorded is null or "Unspecified") return requested;
        if (requested != "Unspecified" && requested != recorded)
            throw new InvalidDataException($"Nature demandée {requested} incompatible avec la nature {recorded} de l'expérience.");
        return recorded;
    }

    /// <summary>Signale une contradiction dans une campagne existante sans modifier les données publiées.</summary>
    public static string? StageWarning(string command, string stage, string? recorded)
    {
        if (!ValidStage(stage)) return "Nature de la ligne inconnue.";
        try
        {
            var expected = ResolveStage(command, recorded, stage);
            return expected == stage ? null : $"Nature non précisée dans la ligne, expérience de nature {expected}.";
        }
        catch (InvalidDataException error) { return error.Message; }
    }

    private static bool IsHash(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static bool Matches(byte[] bytes, long length, string hash) =>
        bytes.LongLength == length && string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), hash, StringComparison.OrdinalIgnoreCase);

    // Les chemins d'un manifeste importé sont déclaratifs. Seul le nom sert de clé dans l'index local.
    private sealed class ImportParameterIndex(Action<string>? warning)
    {
        private readonly ILookup<string, FileInfo> _files = LocalFiles()
            .ToLookup(file => file.Name, StringComparer.OrdinalIgnoreCase);

        private static IEnumerable<FileInfo> LocalFiles()
        {
            var root = new DirectoryInfo("configs");
            if (!root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint)) return [];
            return root.EnumerateFiles("*.json", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                MatchCasing = MatchCasing.CaseInsensitive
            });
        }

        public byte[] Resolve(ExperimentFileFingerprint input)
        {
            var name = Path.GetFileName(input.Path.Replace('\\', '/'));
            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
                throw new InvalidDataException("Nom de fichier JSON invalide.");
            if (!_files.Contains(name)) throw new InvalidDataException("Fichier local absent.");
            byte[]? match = null;
            foreach (var file in _files[name])
            {
                if (file.Length != input.Length) continue;
                var bytes = File.ReadAllBytes(file.FullName);
                if (!Matches(bytes, input.Length, input.Sha256)) continue;
                if (match is not null) throw new InvalidDataException("Plusieurs fichiers locaux identiques.");
                match = bytes;
            }
            return match ?? throw new InvalidDataException("Longueur ou empreinte locale différente.");
        }

        public void Warn(string id, string role, string reason) =>
            warning?.Invoke($"Avertissement pour {id} — paramètres {role} inconnus. {reason}");
    }

    private static CampaignJob Project(
        string id,
        string stage,
        ExperimentManifestDocument manifest,
        byte[] reportBytes,
        ImportParameterIndex? index = null
    ) {
        using var report = JsonDocument.Parse(reportBytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var metrics = ReportMetrics.Read(manifest.Experiment, report.RootElement);
        if (metrics.Count == 0) throw new InvalidDataException("Aucune variante dans le rapport.");
        var parameters = new Dictionary<string, JsonElement>();
        var imported = index is not null;
        decimal? budget = null;
        bool? enabled = null;
        // Les options de la simulation prévalent sur le réglage de la stratégie.
        foreach (var input in manifest.Inputs.Where(i => i.Role is "config" or "options" or "plans")
                     .OrderBy(i => i.Role, StringComparer.Ordinal))
        {
            try
            {
                var bytes = index is null ? File.ReadAllBytes(input.Path) : index.Resolve(input);
                if (!imported && !Matches(bytes, input.Length, input.Sha256))
                    throw new InvalidDataException("Paramètres modifiés depuis le calcul.");
                using var reader = new StreamReader(new MemoryStream(bytes));
                var parameter = JsonSerializer.Deserialize<JsonElement>(reader.ReadToEnd(), _json);
                if (imported && parameter.ValueKind != (input.Role == "plans" ? JsonValueKind.Array : JsonValueKind.Object))
                    throw new InvalidDataException("Structure JSON incompatible.");
                if (input.Role == "config" && parameter.ValueKind == JsonValueKind.Object)
                {
                    if (parameter.TryGetProperty("riskBudgetUsd", out var risk)) budget = risk.GetDecimal();
                    if (parameter.TryGetProperty("riskLimits", out var limits))
                    {
                        if (limits.ValueKind == JsonValueKind.Object)
                            enabled = ReadDrawdownSetting(limits, imported);
                        else if (imported && limits.ValueKind != JsonValueKind.Null)
                            throw new InvalidDataException("Structure de riskLimits incompatible.");
                    }
                }
                if (input.Role == "options" && parameter.ValueKind == JsonValueKind.Object)
                    enabled = ReadDrawdownSetting(parameter, imported);
                parameters.Add(input.Role, parameter);
            }
            catch (Exception error) when (index is not null && IsExperimentError(error))
            {
                if (input.Role == "config") budget = null;
                if (input.Role is "config" or "options") enabled = null;
                index.Warn(id, input.Role, error.Message);
            }
        }
        return new(id, stage, manifest.Experiment, metrics, manifest)
        {
            Parameters = JsonSerializer.SerializeToElement(parameters),
            RiskBudgetUsd = budget,
            DrawdownLimitEnabled = enabled
        };
    }

    // On ne transpose pas rétroactivement les valeurs par défaut actuelles à un ancien binaire.
    private static bool? ReadDrawdownSetting(JsonElement limits, bool imported) =>
        limits.TryGetProperty("drawdownLimitEnabled", out var flag) ? flag.GetBoolean() : imported ? null : true;
}
