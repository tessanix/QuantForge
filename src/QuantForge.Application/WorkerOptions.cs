namespace QuantForge.Application;

public sealed record WorkerOptions(
    int Workers = 1,
    int MemoryMiB = 1024,
    int BufferMiB = 16,
    string? Checkpoint = null,
    int? PauseAfter = null,
    bool Progress = false,
    string? Detail = null,
    CancellationToken Cancellation = default,
    Action<string>? ReportProgress = null
) {
    internal void Validate()
    {
        if (Workers <= 0 || MemoryMiB <= 0 || BufferMiB <= 0 || PauseAfter <= 0)
            throw new ArgumentException("Les limites d'exécution doivent être positives.");
        if (PauseAfter.HasValue && Checkpoint is null)
            throw new ArgumentException("--pause-after exige un répertoire --checkpoint.");
        if (BufferMiB >= MemoryMiB)
            throw new ArgumentException("Le tampon doit laisser de la mémoire aux simulations.");
    }
}
