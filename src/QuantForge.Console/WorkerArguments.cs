using System.Globalization;
using QuantForge.Application;

internal static class WorkerArguments
{
    public static WorkerOptions Parse(string[] args)
    {
        var options = new WorkerOptions();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var name = args[i];
            if (!seen.Add(name)) throw new ArgumentException($"Option répétée {name}.");
            if (name == "--progress")
            {
                options = options with { Progress = true };
                continue;
            }
            if (++i == args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Valeur manquante pour {name}.");
            var value = args[i];
            int Positive() => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
                ? n : throw new ArgumentException($"Entier positif requis pour {name}.");
            options = name switch
            {
                "--workers" => options with { Workers = Positive() },
                "--memory-mib" => options with { MemoryMiB = Positive() },
                "--buffer-mib" => options with { BufferMiB = Positive() },
                "--checkpoint" => options with { Checkpoint = Path.GetFullPath(value) },
                "--pause-after" => options with { PauseAfter = Positive() },
                "--detail" => options with { Detail = value },
                _ => throw new ArgumentException($"Option inconnue {name}.")
            };
        }
        return options;
    }
}
