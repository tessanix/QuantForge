using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class CliDrawdownSwitchTests
{
    [Fact]
    public async Task ExplicitFalseDisablesOnlyDrawdownInTheSyntheticBacktest()
    {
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
            var enabled = await RunBacktest(strategy, options, history);
            await File.WriteAllTextAsync(options, "{" + baseOptions + ",\"drawdownLimitEnabled\":false}");
            var disabled = await RunBacktest(strategy, options, history);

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

    private static async Task<string> RunBacktest(string strategy, string options, string history)
    {
        var definition = SyntheticDefinition.Write(Path.GetDirectoryName(history)!, "ORB", "Backtest", strategy,
            new { options, data = history });
        var result = await ConsoleTestRunner.Run("experiment-run", definition);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return result.Stdout;
    }
}
