using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Application;

/// <summary>Les résultats en attente disposent chacun d'une fraction fixe du tampon de sortie.</summary>
internal sealed class ResultBuffer : IDisposable
{
    private readonly Lazy<DirectoryInfo> _root = new(() => Directory.CreateTempSubdirectory("quantforge-results-"));
    private long _spills;
    public long Spills => Interlocked.Read(ref _spills);

    internal sealed record Pending(CampaignJob Job, string? Path = null, byte[]? Digest = null);
    private sealed record Payload(JsonElement? Parameters, JsonElement? Transactions);

    public Pending Hold(CampaignJob job, long slotBytes)
    {
        static int Size(JsonElement? value) => value.HasValue ? Encoding.UTF8.GetByteCount(value.Value.GetRawText()) : 0;
        var length = (job.Trace?.LongLength ?? 0L) + Size(job.Parameters) + Size(job.Transactions);
        if (length <= slotBytes) return new(job);

        // Écrire la trace en binaire pour ne pas générer une seconde copie en base64 dans la file.
        var path = Path.Combine(_root.Value.FullName, Guid.NewGuid().ToString("N"));
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(job.Trace?.Length ?? -1);
        if (job.Trace is not null) writer.Write(job.Trace);
        JsonSerializer.Serialize(stream, new Payload(job.Parameters, job.Transactions));
        stream.Position = 0;
        Interlocked.Increment(ref _spills);
        return new(job with { Trace = null, Parameters = null, Transactions = null }, path, SHA256.HashData(stream));
    }

    public static CampaignJob Take(Pending pending)
    {
        if (pending.Path is null) return pending.Job;
        using var stream = new FileStream(pending.Path, FileMode.Open, FileAccess.Read, FileShare.None,
            65536, FileOptions.DeleteOnClose);
        if (!SHA256.HashData(stream).AsSpan().SequenceEqual(pending.Digest))
            throw new InvalidDataException("Résultat temporaire corrompu.");
        stream.Position = 0;
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var length = reader.ReadInt32();
        var trace = length < 0 ? null : reader.ReadBytes(length);
        var payload = JsonSerializer.Deserialize<Payload>(stream)
            ?? throw new InvalidDataException("Résultat temporaire incomplet.");
        return pending.Job with { Trace = trace, Parameters = payload.Parameters, Transactions = payload.Transactions };
    }

    public void Dispose()
    {
        if (!_root.IsValueCreated) return;
        // Répertoire privé de cette seule exécution. Les travailleurs ont tous été attendus.
        foreach (var file in _root.Value.EnumerateFiles()) file.Delete();
        _root.Value.Delete();
    }
}
