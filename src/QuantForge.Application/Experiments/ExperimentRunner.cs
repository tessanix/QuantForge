using System.Text.Json;
using System.Text;
using QuantForge.Backtesting;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;

namespace QuantForge.Application;

public sealed record ExperimentOutput(byte[] Bytes, bool Complete, ExperimentManifestDocument Manifest);

public static class ExperimentRunner
{
    public static BacktestReport Backtest(OpeningRangeBreakoutSettings settings, BacktestOptions options, string historyPath) =>
        EquityBacktestEngine.Run(settings, options, DemoCsv.Parse(File.ReadLines(historyPath)), DemoCsv.Schedule);

    public static ExperimentOutput RunDefinition(string path, string? manifestPath = null) =>
        RunDefinition(ExperimentDefinition.Read(path), manifestPath);

    internal static ExperimentOutput RunDefinition(LoadedDefinition loaded, string? manifestPath = null)
    {
        var request = loaded.Request;
        var adapter = request.Adapter;
        var protocol = loaded.Definition.Protocol;
        var source = ExperimentSourceIdentity.Capture(Directory.GetCurrentDirectory(), protocol);
        var session = adapter.StartManifest(request, protocol, source).WithInput(loaded.File);

        var result = adapter.Run(request);
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(result.Report, ExplorationSupport.Json) + Environment.NewLine);
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["stage"] = loaded.Definition.Stage,
            ["strategy"] = loaded.Definition.Strategy,
            ["mode"] = loaded.Definition.Mode
        };
        var manifest = manifestPath is null
            ? session.Create(request.Command, bytes, metadata)
            : session.WriteNew(manifestPath, request.Command, bytes, metadata);
        return new(bytes, result.Complete, manifest);
    }
}
