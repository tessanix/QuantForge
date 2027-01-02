using System.Text.Json;
using QuantForge.Application;
using QuantForge.Backtesting;
using QuantForge.Core.Strategies;
using Xunit;

namespace QuantForge.Tests;

public sealed class ApplicationContractTests
{
    [Fact]
    public void BacktestUsesTypedSettingsWithoutConsole()
    {
        var configs = Path.Combine(ConsoleTestRunner.FindRoot(), "configs");
        T Load<T>(string name) => JsonSerializer.Deserialize<T>(
            File.ReadAllText(Path.Combine(configs, name)), JsonSerializerOptions.Web)!;
        var report = ExperimentRunner.Backtest(Load<OpeningRangeBreakoutSettings>("orb/strategyProfiles/orb-v1.json"),
            Load<BacktestOptions>("examples/orb/backtest-demo.json"), Path.Combine(configs, "examples/orb/history-demo.csv"));

        Assert.Equal(2221.168168m, report.FinalUsd);
        Assert.DoesNotContain(typeof(ExperimentRunner).Assembly.GetReferencedAssemblies(),
            assembly => assembly.Name == "QuantForge.Console");
    }

    [Fact]
    public async Task CancellationPrecedesPlanLoading()
    {
        var options = new WorkerOptions(Cancellation: new CancellationToken(true));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExplorationRunner.RunAsync("missing.json", "unused", options));
    }

    [Fact]
    public async Task WorkerLimitsAreEnforcedWithoutConsole()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            ExplorationRunner.RunAsync("missing.json", "unused", new WorkerOptions(Workers: 0)));
    }
}
