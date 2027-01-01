#:project ../../src/QuantForge.Infrastructure/QuantForge.Infrastructure.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;

// Six processus Release séquentiels, sans séries facultatives, sur les mêmes séances fictives.
if (args.Length != 1 || Directory.Exists(args[0]) || File.Exists(args[0]))
{
    Console.Error.WriteLine("Usage : dotnet run --file tools/benchmarks/MeasureExploration.cs -- <nouveau-dossier>");
    return 2;
}

var directory = Directory.CreateDirectory(args[0]).FullName;
var output = new JsonSerializerOptions { WriteIndented = true };
var samples = new List<object>();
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
    JsonElement[]? reference = null;
    string? identity = null;
    foreach (var detail in new[] { "Summary", "Trades", "Full" })
    {
        var destination = Path.Combine(directory, $"{detail}-{count}");
        var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var argument in new[] { "src/QuantForge.Console/bin/Release/net10.0/QuantForge.Console.dll",
                     "explore", path, destination, "--detail", detail })
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Console absente.");
        var stdout = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidDataException($"Campagne {detail} en échec.");
        var run = JsonElement.Parse(stdout);
        identity ??= run.GetProperty("planId").GetString();
        if (run.GetProperty("planId").GetString() != identity) throw new InvalidDataException("Identité du plan modifiée.");
        var timer = Stopwatch.StartNew();
        var rows = CampaignStore.Read(destination).ToArray();
        timer.Stop();
        if (rows.Length != count || rows.Any(r => r.Status != "Complete" || r.Detail != detail))
            throw new InvalidDataException("Nombre ou état des essais incorrect.");
        var values = rows.Select(r => JsonSerializer.SerializeToElement(r with { ReportSha256 = null, Detail = null })).ToArray();
        reference ??= values;
        for (var i = 0; i < values.Length; i++)
            if (!JsonElement.DeepEquals(reference[i], values[i]))
                throw new InvalidDataException($"Divergence {detail}, essai {i + 1}.");
        var result = new
        {
            count, detail, identity, metricsMatched = true,
            trades = rows.Sum(r => r.Metrics!.Trades), inactive = rows.Count(r => r.Metrics!.Trades == 0),
            preparationMs = run.GetProperty("preparationMs"), simulationMs = run.GetProperty("simulationMs"),
            totalMs = run.GetProperty("totalMs"), readMs = timer.Elapsed.TotalMilliseconds,
            diagnostics = run.GetProperty("diagnostics"),
            bytes = new DirectoryInfo(destination).GetFiles().Sum(f => f.Length)
        };
        samples.Add(result);
        Console.WriteLine(JsonSerializer.Serialize(result));
    }
    CompareTransactions(directory, count);
}
using var file = new FileStream(Path.Combine(directory, "measurements.json"), FileMode.CreateNew);
JsonSerializer.Serialize(file, samples, output);
return 0;

static void CompareTransactions(string root, int count)
{
    StreamReader Open(string mode) => new(new GZipStream(
        File.OpenRead(Path.Combine(root, $"{mode}-{count}", "evidence.jsonl.gz")), CompressionMode.Decompress));
    using var trades = Open("Trades");
    using var full = Open("Full");
    for (var i = 1; i <= count; i++)
    {
        var list = JsonElement.Parse(trades.ReadLine()!);
        var report = JsonElement.Parse(full.ReadLine()!);
        if (!JsonElement.DeepEquals(list.GetProperty("parameters"), report.GetProperty("parameters")))
            throw new InvalidDataException($"Paramètres différents au rang {i}.");
        var transactions = list.GetProperty("transactions");
        using var native = JsonDocument.Parse(report.GetProperty("trace").GetBytesFromBase64());
        var index = 0;
        foreach (var session in native.RootElement.GetProperty("sessions").EnumerateArray())
        foreach (var trade in session.GetProperty("trades").EnumerateArray())
        {
            var item = transactions[index++];
            var symbol = trade.GetProperty("symbol").GetString();
            var reason = trade.GetProperty("reason").GetString();
            DateTimeOffset EventTime(string? kind) => session.GetProperty("events").EnumerateArray()
                .Single(e => e.GetProperty("symbol").GetString() == symbol && e.GetProperty("kind").GetString() == kind)
                .GetProperty("atUtc").GetDateTimeOffset();
            if (item.GetProperty("instrument").GetString() != symbol || !item.GetProperty("isLong").GetBoolean() ||
                item.GetProperty("entryAtUtc").GetDateTimeOffset() != EventTime("Filled") ||
                item.GetProperty("exitAtUtc").GetDateTimeOffset() != EventTime(reason) ||
                item.GetProperty("sessionDate").GetString() != session.GetProperty("date").GetString() ||
                item.GetProperty("quantity").GetInt32() != trade.GetProperty("shares").GetInt32() ||
                item.GetProperty("entryPrice").GetDecimal() != trade.GetProperty("entryUsd").GetDecimal() ||
                item.GetProperty("exitPrice").GetDecimal() != trade.GetProperty("exitUsd").GetDecimal() ||
                item.GetProperty("netUsd").GetDecimal() != trade.GetProperty("netUsd").GetDecimal() ||
                item.GetProperty("feesUsd").GetDecimal() != trade.GetProperty("feesUsd").GetDecimal() ||
                item.GetProperty("reason").GetString() != reason)
                throw new InvalidDataException($"Transaction {index} différente au rang {i}.");
        }
        if (index != transactions.GetArrayLength()) throw new InvalidDataException($"Transactions excédentaires au rang {i}.");
    }
}
