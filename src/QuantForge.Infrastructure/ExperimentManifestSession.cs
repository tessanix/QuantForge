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
    private readonly IReadOnlyList<ExperimentFileFingerprint> _inputs;
    private readonly ExperimentSourceSnapshot? _sourceIdentity;

    private ExperimentManifestSession(IReadOnlyList<ExperimentFileFingerprint> inputs, ExperimentSourceSnapshot? sourceIdentity)
    {
        _inputs = inputs;
        _sourceIdentity = sourceIdentity;
    }

    public static ExperimentManifestSession Start(IReadOnlyDictionary<string, string> files, ExperimentSourceSnapshot? sourceIdentity = null)
    {
        if (sourceIdentity is not null) ExperimentSourceIdentity.Verify(sourceIdentity);
        return new(ExperimentFileManifest.Capture(files), sourceIdentity);
    }

    /// <summary>Écrit exclusivement un nouveau fichier ; les octets du rapport sont fournis par l'appelant.</summary>
    public ExperimentManifestDocument WriteNew(
        string path,
        string experiment,
        byte[] reportBytes,
        IReadOnlyDictionary<string, string>? metadata = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(experiment);
        ArgumentNullException.ThrowIfNull(reportBytes);
        if (metadata is not null && metadata.Any(item => string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.Value)))
            throw new ArgumentException("Métadonnée explicite invalide.", nameof(metadata));
        ExperimentFileManifest.Verify(_inputs);
        if (_sourceIdentity is not null) ExperimentSourceIdentity.Verify(_sourceIdentity);
        var document = new ExperimentManifestDocument("qf.experiment.v1", experiment, DateTimeOffset.UtcNow, System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            _inputs, reportBytes.LongLength, Convert.ToHexString(SHA256.HashData(reportBytes)).ToLowerInvariant())
            { SourceIdentity = _sourceIdentity, Metadata = metadata };
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(stream, document, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return document;
    }
}
