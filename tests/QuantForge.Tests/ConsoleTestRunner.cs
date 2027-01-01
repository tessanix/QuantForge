using System.Diagnostics;
using System.Reflection;

namespace QuantForge.Tests;

internal static class ConsoleTestRunner
{
    private static readonly string _console = BuildPath("ConsoleTarget");
    private static readonly string _root = BuildPath("WorkspaceRoot");

    internal static Task<CommandResult> Run(params string[] args) => RunWithTimeout(TimeSpan.FromSeconds(30), args);

    internal static Task<CommandResult> RunWithTimeout(TimeSpan limit, params string[] args) =>
        RunProcess(limit, args, null);

    internal static Task<CommandResult> RunWithTempDirectory(string temporaryDirectory, params string[] args) =>
        RunProcess(TimeSpan.FromSeconds(30), args, temporaryDirectory);

    internal static Task<CommandResult> RunFrom(string root, params string[] args) =>
        RunProcess(TimeSpan.FromSeconds(30), args, null, root);

    private static async Task<CommandResult> RunProcess(
        TimeSpan limit,
        string[] args,
        string? temporaryDirectory,
        string? root = null
    ) {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root ?? _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        // Les scénarios CLI restent entièrement hors ligne, même sur un poste configuré pour Alpaca.
        start.Environment.Remove("ALPACA_API_KEY");
        start.Environment.Remove("ALPACA_API_SECRET");
        if (temporaryDirectory is not null)
            foreach (var name in new[] { "TEMP", "TMP", "TMPDIR" }) start.Environment[name] = temporaryDirectory;
        start.ArgumentList.Add(_console);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Console non démarrée.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(limit);
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        return new(process.ExitCode, await stdout, await stderr);
    }

    internal static string FindRoot() => _root;

    private static string BuildPath(string key) =>
        typeof(ConsoleTestRunner).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == key).Value
            ?? throw new InvalidOperationException($"Chemin de compilation absent pour {key}.");

    internal sealed record CommandResult(int ExitCode, string Stdout, string Stderr);
}
