using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class CliDrawdownSwitchTests
{
    [Fact]
    public async Task ExplicitFalseDisablesOnlyDrawdownInTheSyntheticBacktest()
    {
        var root = FindRoot();
        var temporary = Path.Combine(Path.GetTempPath(), "quantforge-drawdown-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            var strategy = Path.Combine(temporary, "strategy.json");
            var options = Path.Combine(temporary, "options.json");
            var history = Path.Combine(temporary, "history.csv");
            await File.WriteAllTextAsync(strategy,
                "{\"openingMinutes\":5,\"lookbackSessions\":1,\"minimumRelativeVolume\":1,\"maxCandidates\":3," +
                "\"stopAtrFraction\":0.1,\"positionCapUsd\":500,\"riskPerTradeEur\":5,\"maxOpenRiskEur\":10}");
            var baseOptions = "\"initialUsd\":2000,\"usdPerEur\":1,\"fixedRoundTripUsd\":1,\"roundTripBps\":0," +
                              "\"dailyLossEur\":100,\"weeklyLossEur\":200,\"drawdownFraction\":0.0001";
            await File.WriteAllTextAsync(history,
                "date,symbol,open,high,low,close,volume,openingVolume,p1,p2,p3,p4,p5\n" +
                "2023-03-01,AAA,98,99,96,99,1000000,6000,100,100,100,100,100\n" +
                "2023-03-02,AAA,98,99,96,99,1000000,6000,100,100,100,100,100\n" +
                "2023-03-03,AAA,98,99,96,99,1000000,6000,100,100,100,100,100\n");

            await File.WriteAllTextAsync(options, "{" + baseOptions + "}");
            var enabled = await Run(root, strategy, options, history);
            await File.WriteAllTextAsync(options, "{" + baseOptions + ",\"drawdownLimitEnabled\":false}");
            var disabled = await Run(root, strategy, options, history);

            using var enabledReport = JsonDocument.Parse(enabled);
            using var disabledReport = JsonDocument.Parse(disabled);
            Assert.True(enabledReport.RootElement.GetProperty("options").GetProperty("drawdownLimitEnabled").GetBoolean());
            Assert.False(disabledReport.RootElement.GetProperty("options").GetProperty("drawdownLimitEnabled").GetBoolean());
            Assert.Contains("DrawdownLimit", enabled, StringComparison.Ordinal);
            Assert.DoesNotContain("DrawdownLimit", disabled, StringComparison.Ordinal);
            Assert.True(disabledReport.RootElement.GetProperty("metrics").GetProperty("tradeCount").GetInt32() >
                        enabledReport.RootElement.GetProperty("metrics").GetProperty("tradeCount").GetInt32());
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    private static async Task<string> Run(string root, string strategy, string options, string history)
    {
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name
            ?? throw new InvalidOperationException("Configuration de test absente.");
        var assembly = Path.Combine(root, "src", "QuantForge.Console", "bin", configuration, "net10.0", "QuantForge.Console.dll");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in new[] { assembly, "backtest", strategy, options, history }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Console non démarrée.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        Assert.True(process.ExitCode == 0, await error);
        return await output;
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "QuantForge.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Racine QuantForge introuvable.");
    }
}
