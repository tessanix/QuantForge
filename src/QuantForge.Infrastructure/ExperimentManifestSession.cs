using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuantForge.Infrastructure;

/// <summary>Empreintes locales, sans preuve d'authenticité ni d'exhaustivité des sources.</summary>
public sealed record ExperimentManifestDocument(
    string Version,
    string Experiment,
    DateTimeOffset CreatedAtUtc,
    string Runtime,
    IReadOnlyList<ExperimentFileFingerprint> Inputs,
    long ReportLength,
    string ReportSha256
) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ExperimentSourceSnapshot? SourceIdentity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Metadata { get; init; }
}

/// <summary>Capture explicite avant calcul et vérification avant écriture du manifeste.</summary>
public sealed class ExperimentManifestSession
{
    public IReadOnlyList<ExperimentFileFingerprint> Inputs { get; }
    private readonly ExperimentSourceSnapshot? _sourceIdentity;

    private ExperimentManifestSession(IReadOnlyList<ExperimentFileFingerprint> inputs, ExperimentSourceSnapshot? sourceIdentity)
    {
        Inputs = Array.AsReadOnly(inputs.ToArray());
        _sourceIdentity = sourceIdentity;
    }

    public static ExperimentManifestSession Start(IReadOnlyDictionary<string, string> files, ExperimentSourceSnapshot? sourceIdentity = null)
    {
        if (sourceIdentity is not null) ExperimentSourceIdentity.Verify(sourceIdentity);
        return new(ExperimentFileManifest.Capture(files), sourceIdentity);
    }

    /// <summary>Rattache une entrée déjà identifiée avant sa lecture sans recalculer les autres références.</summary>
    public ExperimentManifestSession WithInput(ExperimentFileFingerprint input)
    {
        ExperimentFileManifest.Verify([input]);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (Inputs.Any(item => item.Role == input.Role || string.Equals(item.Path, input.Path, comparison)))
            throw new ArgumentException("Entrée de manifeste déjà déclarée.", nameof(input));
        return new([.. Inputs, input], _sourceIdentity);
    }

    /// <summary>Écrit exclusivement un nouveau fichier ; les octets du rapport sont fournis par l'appelant.</summary>
    public ExperimentManifestDocument WriteNew(
        string path,
        string experiment,
        byte[] reportBytes,
        IReadOnlyDictionary<string, string>? metadata = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var document = Create(experiment, reportBytes, metadata);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(stream, document, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return document;
    }

    /// <summary>Vérifie les entrées et prépare le même manifeste pour une campagne en flux.</summary>
    public ExperimentManifestDocument Create(
        string experiment,
        byte[] reportBytes,
        IReadOnlyDictionary<string, string>? metadata = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(experiment);
        ArgumentNullException.ThrowIfNull(reportBytes);
        if (metadata is not null && metadata.Any(item => string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.Value)))
            throw new ArgumentException("Métadonnée explicite invalide.", nameof(metadata));
        ExperimentFileManifest.Verify(Inputs);
        if (_sourceIdentity is not null) ExperimentSourceIdentity.Verify(_sourceIdentity);
        var document = new ExperimentManifestDocument("qf.experiment.v1", experiment, DateTimeOffset.UtcNow, System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            Inputs, reportBytes.LongLength, Convert.ToHexString(SHA256.HashData(reportBytes)).ToLowerInvariant())
            { SourceIdentity = _sourceIdentity, Metadata = metadata };
        return document;
    }
}
