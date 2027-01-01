#:project ../../src/QuantForge.Infrastructure/QuantForge.Infrastructure.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;

// Chaque mesure démarre un processus Release distinct. La lecture de contrôle a lieu hors chronométrage.
if (args.Length != 1 || Directory.Exists(args[0]) || File.Exists(args[0]))
{
    Console.Error.WriteLine("Usage : dotnet run --file tools/benchmarks/MeasureParallel.cs -- <nouveau-dossier>");
    return 2;
}

var directory = Directory.CreateDirectory(args[0]).FullName;
var output = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var runs = new List<Measurement>();
int[][] orders = [[1, 2, 4, 8], [8, 4, 2, 1], [4, 1, 8, 2]];
foreach (var count in new[] { 100, 1000 })
{
    var plan = JsonNode.Parse(File.ReadAllText("configs/examples/orb/orb-grid-demo.json"))!.AsObject();
    plan.Remove("includeTrace");
    plan.Remove("includeSessions");
    plan["triggerTicks"] = JsonSerializer.SerializeToNode(Enumerable.Range(1, 10));
    plan["minimumRelativeVolume"] = JsonSerializer.SerializeToNode(
        Enumerable.Range(0, count / 10).Select(i => 0.75m + i * 10m / count));
    var path = Path.Combine(directory, $"orb-{count}.json");
    File.WriteAllText(path, plan.ToJsonString(output));
    string? identity = null;
    foreach (var detail in count == 100 ? new[] { "Summary", "Trades", "Full" } : new[] { "Summary" })
    {
        int[][] passes = detail == "Summary" ? orders : [[1, 4]];
        Measurement? reference = null;
        for (var pass = 0; pass < passes.Length; pass++)
        foreach (var workers in passes[pass])
        {
            var name = $"{detail}-{count}-w{workers}-r{pass + 1}";
            var destination = Path.Combine(directory, name);
            var run = await Execute(path, destination, detail, workers);
            identity ??= run.GetProperty("planId").GetString();
            if (string.IsNullOrEmpty(identity) || run.GetProperty("planId").GetString() != identity)
                throw new InvalidDataException($"Identité du plan modifiée pour {name}.");
            var diagnostics = run.GetProperty("diagnostics");
            var effective = diagnostics.GetProperty("effectiveWorkers").GetInt32();
            if (diagnostics.GetProperty("requestedWorkers").GetInt32() != workers || effective < 1 || effective > workers)
                throw new InvalidDataException($"Nombre de travailleurs incohérent pour {name}.");

            var summary = run.GetProperty("summary");
            var rowsHash = summary.GetProperty("rowsSha256").GetString()!;
            var evidenceHash = summary.GetProperty("evidenceSha256").GetString()!;
            var manifest = JsonElement.Parse(File.ReadAllBytes(Path.Combine(destination, "campaign.json")));
            if (!JsonElement.DeepEquals(summary, manifest)) throw new InvalidDataException($"Manifeste incohérent pour {name}.");
            // CampaignStore.Read vérifie les deux empreintes et les décomptes à la fin de l'énumération.
            var rows = 0;
            long trades = 0;
            foreach (var row in CampaignStore.Read(destination))
            {
                if (row.Job != ++rows || row.Index != 1 || row.Status != "Complete" || row.Detail != detail ||
                    row.Metrics is null || (row.ReportSha256 is not null) != (detail == "Full"))
                    throw new InvalidDataException($"Essai {rows} absent, hors ordre ou incomplet dans {name}.");
                trades += row.Metrics.Trades;
            }
            if (rows != count) throw new InvalidDataException($"Nombre d'essais incorrect dans {name}.");
            var rowsIdentical = reference is null || reference.RowsSha256 == rowsHash;
            var evidenceIdentical = reference is null || reference.EvidenceSha256 == evidenceHash;
            if (reference is null || !evidenceIdentical)
                CompareStream(destination, reference?.Name, "evidence", count);
            if (!rowsIdentical) CompareStream(destination, reference!.Name, "runs", count);
            var measurement = new Measurement(name, detail, count, pass + 1, workers, effective, identity, trades,
                run.GetProperty("preparationMs").GetDouble(), run.GetProperty("simulationMs").GetDouble(),
                run.GetProperty("totalMs").GetDouble(), diagnostics.GetProperty("allocatedBytes").GetInt64(),
                diagnostics.GetProperty("peakWorkingSetBytes").GetInt64(),
                new DirectoryInfo(destination).GetFiles().Sum(f => f.Length),
                rowsHash, evidenceHash, rowsIdentical && evidenceIdentical, diagnostics);
            reference ??= measurement;
            runs.Add(measurement);
        }
    }
}

var medians = runs.GroupBy(r => new { r.Count, r.Detail, r.Workers }).Select(group =>
{
    var baseline = runs.Where(r => r.Count == group.Key.Count && r.Detail == group.Key.Detail && r.Workers == 1);
    var totalMs = Median(group.Select(r => r.TotalMs));
    var simulationMs = Median(group.Select(r => r.SimulationMs));
    return new
    {
        group.Key.Count, group.Key.Detail, group.Key.Workers,
        effectiveWorkers = group.Select(r => r.EffectiveWorkers).Distinct().Single(),
        repetitions = group.Count(), totalMs, simulationMs,
        totalSpeedup = Median(baseline.Select(r => r.TotalMs)) / totalMs,
        simulationSpeedup = Median(baseline.Select(r => r.SimulationMs)) / simulationMs,
        trialsPerSecond = group.Key.Count * 1000d / totalMs,
        allocatedBytes = Median(group.Select(r => (double)r.AllocatedBytes)),
        peakWorkingSetBytes = Median(group.Select(r => (double)r.PeakWorkingSetBytes)),
        identicalBytes = group.All(r => r.IdenticalBytes)
    };
}).ToArray();
var report = new { processorCount = Environment.ProcessorCount, parity = true, medians, runs };
using var file = new FileStream(Path.Combine(directory, "measurements.json"), FileMode.CreateNew);
JsonSerializer.Serialize(file, report, output);
foreach (var item in medians) Console.WriteLine(JsonSerializer.Serialize(item, JsonSerializerOptions.Web));
return 0;

static double Median(IEnumerable<double> values)
{
    var ordered = values.Order().ToArray();
    return ordered[ordered.Length / 2]; // Un contrôle ou trois passages.
}

static async Task<JsonElement> Execute(
    string path,
    string destination,
    string detail,
    int workers
) {
    var info = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
    };
    foreach (var argument in new[] { "src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll",
                 "explore", path, destination, "--detail", detail, "--workers", workers.ToString(CultureInfo.InvariantCulture) })
        info.ArgumentList.Add(argument);
    using var process = Process.Start(info) ?? throw new InvalidOperationException("Console absente.");
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0) throw new InvalidDataException($"Campagne {destination} en échec. {await stderr}");
    return JsonElement.Parse(await stdout);
}

static void CompareStream(
    string destination,
    string? reference,
    string stream,
    int count
) {
    StreamReader Open(string folder) => new(new GZipStream(
        File.OpenRead(Path.Combine(folder, stream + ".jsonl.gz")), CompressionMode.Decompress));
    using var actual = Open(destination);
    using var expected = reference is null ? null : Open(Path.Combine(Path.GetDirectoryName(destination)!, reference));
    var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
    for (var ordinal = 1; ordinal <= count; ordinal++)
    {
        var line = actual.ReadLine() ?? throw new InvalidDataException($"Ligne {ordinal} absente de {stream}.");
        var value = JsonElement.Parse(line, options);
        if (value.GetProperty("job").GetInt64() != ordinal ||
            stream == "evidence" && value.GetProperty("parameters").GetProperty("trial")
                .GetProperty("key").GetProperty("ordinal").GetInt64() != ordinal ||
            expected is not null && (expected.ReadLine() is not { } baseline ||
                !JsonElement.DeepEquals(JsonElement.Parse(baseline, options), value)))
            throw new InvalidDataException($"Divergence dans {destination}, flux {stream}, essai {ordinal}.");
    }
    if (actual.ReadLine() is not null || expected?.ReadLine() is not null)
        throw new InvalidDataException($"Lignes excédentaires dans {stream}.");
}

internal sealed record Measurement(
    string Name,
    string Detail,
    int Count,
    int Pass,
    int Workers,
    int EffectiveWorkers,
    string PlanId,
    long Trades,
    double PreparationMs,
    double SimulationMs,
    double TotalMs,
    long AllocatedBytes,
    long PeakWorkingSetBytes,
    long Bytes,
    string RowsSha256,
    string EvidenceSha256,
    bool IdenticalBytes,
    JsonElement Diagnostics);
