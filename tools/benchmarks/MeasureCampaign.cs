#:project ../../src/QuantForge.Infrastructure/QuantForge.Infrastructure.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.Text.Json;
using QuantForge.Infrastructure.Reporting;

// Essai de volume du stockage uniquement. Aucun prix, signal, ordre, manifeste de marché ou gain réel.
if (args.Length != 2 || !int.TryParse(args[0], out var count) || count <= 0)
{
    Console.Error.WriteLine("Usage : dotnet run --file tools/benchmarks/MeasureCampaign.cs -- <nombre> <nouveau-dossier>");
    return 2;
}

var timer = Stopwatch.StartNew();
var summary = await CampaignStore.WriteNew(args[1], Generate(count));
var write = timer.Elapsed;
timer.Restart();
var rows = CampaignStore.Read(args[1]).LongCount();
var read = timer.Elapsed;
if (rows != count || summary.Complete != count || summary.NoTrades != (count + 9L) / 10)
    throw new InvalidDataException("Mesures synthétiques perdues.");
Console.WriteLine(JsonSerializer.Serialize(new
{
    rows,
    bytes = new DirectoryInfo(args[1]).GetFiles().Sum(file => file.Length),
    writeSeconds = write.TotalSeconds,
    readSeconds = read.TotalSeconds,
    peakWorkingSetBytes = Process.GetCurrentProcess().PeakWorkingSet64
}));
return 0;

static async IAsyncEnumerable<CampaignJob> Generate(int count)
{
    for (var i = 0; i < count; i++)
    {
        if (i % 8192 == 0) await Task.Yield();
        var trades = i % 10;
        var metrics = new ReportMetrics("Volume", "Synthétique", null, null, null, null, trades,
            trades == 0 ? 0 : (i % 241 - 120) / 4m, trades * 0.7m, null, null, null, true, null);
        yield return new($"volume-{i}", "Synthetic", "volume", [metrics], null)
        {
            Parameters = JsonSerializer.SerializeToElement(new { x = i % 100, y = i / 100 })
        };
    }
}
