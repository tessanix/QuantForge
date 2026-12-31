using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class CliIntegrationTests
{
    private static readonly string _root = FindRoot();

    [Fact]
    public async Task ValidateAndSizeExamplesMatchTheDocumentedContract()
    {
        var validation = await Run("validate", "configs/orb-v1.json");
        Assert.Equal(0, validation.ExitCode);
        Assert.Contains("valide", validation.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(validation.Stderr);

        var sizing = await Run("size", "configs/orb-v1.json", "configs/sizing-example.json");
        Assert.Equal(0, sizing.ExitCode);
        using var result = JsonDocument.Parse(sizing.Stdout);
        Assert.Equal(5, result.RootElement.GetProperty("shares").GetInt32());
        Assert.Equal(2.40m, result.RootElement.GetProperty("riskUsd").GetDecimal());
    }

    [Theory]
    [InlineData("ichimoku-csv-v1-diagnostic")]
    [InlineData("ichimoku-csv-v1-provenance")]
    [InlineData("ichimoku-csv-v1-resolved")]
    [InlineData("ichimoku-csv-v1-equal-events")]
    public async Task DiagnosticCommandsRequireTheirCompleteArguments(string command)
    {
        var result = await Run(command);
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Usage", result.Stderr);
    }

    [Theory]
    [InlineData("ichimoku-csv-v1-diagnostic", false)]
    [InlineData("ichimoku-csv-v1-provenance", true)]
    [InlineData("ichimoku-csv-v1-resolved", true)]
    [InlineData("ichimoku-csv-v1-equal-events", true)]
    public async Task DiagnosticCommandsRejectUnknownCoverageAssumption(string command, bool hasProvenance)
    {
        var args = new List<string> { command, "options.json", "bars.csv", "sessions.json", "rolls.json", "status", "status.json", "Unknown" };
        if (hasProvenance) args.AddRange(["normalized", "raw"]);
        var result = await Run(args.ToArray());
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Usage", result.Stderr);
    }

    [Fact]
    public async Task MissingConfigurationIsAnInputError()
    {
        var result = await Run("validate", Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.NotEmpty(result.Stderr);
    }

    [Fact]
    public async Task DiagnosticRejectsAlteredStatusEvidence()
    {
        var root = Path.Combine(Path.GetTempPath(), "quantforge-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var sessions = new[]
            {
                new { openUtc = "2022-01-03T19:00:00Z", closeUtc = "2022-01-03T21:00:00Z", liquidationBarStartUtc = "2022-01-03T20:40:00Z", scheduleKnownAtUtc = "2022-01-01T00:00:00Z" },
                new { openUtc = "2022-01-04T19:00:00Z", closeUtc = "2022-01-04T21:00:00Z", liquidationBarStartUtc = "2022-01-04T20:40:00Z", scheduleKnownAtUtc = "2022-01-01T00:00:00Z" }
            };
            var rolls = new[] { new { contractId = "ESH2", startUtc = "2022-01-03T19:00:00Z", endUtc = "2022-01-04T22:00:00Z", knownAtUtc = "2022-01-01T00:00:00Z" } };
            var status = new { source = "Databento GLBX.MDP3", statusCoverageAssumption = "AssumedCompleteStatusFeed", segments = new[] { new { contractId = "ESH2", instrumentId = "1", startUtc = "2022-01-03T19:00:00Z", endUtc = "2022-01-04T22:00:00Z", statusSha256 = new string('0', 64) } } };
            var sessionsPath = Path.Combine(root, "sessions.json");
            var rollsPath = Path.Combine(root, "rolls.json");
            var statusPath = Path.Combine(root, "status.json");
            await File.WriteAllTextAsync(sessionsPath, JsonSerializer.Serialize(sessions));
            await File.WriteAllTextAsync(rollsPath, JsonSerializer.Serialize(rolls));
            await File.WriteAllTextAsync(statusPath, JsonSerializer.Serialize(status));
            await File.WriteAllTextAsync(Path.Combine(root, "ESH2.csv"), "altered");
            var result = await Run("ichimoku-csv-v1-diagnostic", "configs/ichimoku-synthetic.json", "unused.csv",
                sessionsPath, rollsPath, root, statusPath, "AssumedCompleteSourceNoTrades");
            Assert.Equal(1, result.ExitCode);
            Assert.Empty(result.Stdout);
            Assert.Contains("Empreinte de statut incompatible", result.Stderr);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public async Task UnknownCommandReturnsUsageWithoutOutput()
    {
        var result = await Run("not-a-command");
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Usage", result.Stderr);
    }

    private static async Task<CommandResult> Run(params string[] args)
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name
            ?? throw new InvalidOperationException("Configuration de test absente.");
        var assembly = Path.Combine(_root, "src", "QuantForge.Console", "bin", configuration, "net10.0", "QuantForge.Console.dll");
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = _root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(assembly);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Console non démarrée.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        return new(process.ExitCode, await stdout, await stderr);
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "QuantForge.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Racine QuantForge introuvable.");
    }

    private sealed record CommandResult(int ExitCode, string Stdout, string Stderr);
}
