using QuantConnect;
using QuantConnect.Algorithm;
using QuantConnect.Configuration;
using QuantConnect.Data;
using QuantConnect.Lean.Engine;
using QuantConnect.Util;
using System.IO.Compression;

Directory.SetCurrentDirectory("bin/demo");
Directory.CreateDirectory("Data/equity/usa/map_files");
var dir = Directory.CreateDirectory("Data/equity/usa/minute/xyz");
var file = Path.Combine(dir.FullName,"20260310_trade.zip");
using (var stream = File.Create(file))
using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
using (var writer = new StreamWriter(zip.CreateEntry("20260310_xyz_minute_trade.csv").Open()))
{
    for (int i=0; i<390; i++)
    {
        int p = i<5 ? 990000 + i*2000 : i<385 ? 1000000 : 1020000;
        writer.WriteLine($"{(570+i)*60000},{p},{p},{p},{p},10000");
    }
}
Config.Set("algorithm-location", typeof(OrbDemo).Assembly.Location);
Config.Set("algorithm-type-name", nameof(OrbDemo));
Config.Set("algorithm-language","CSharp");
Config.Set("live-mode","false");
Config.Set("data-folder",Path.GetFullPath("Data"));
Config.Set("messaging-handler","QuantConnect.Messaging.Messaging");
Config.Set("job-queue-handler","QuantConnect.Queues.JobQueue");
Config.Set("api-handler","QuantConnect.Api.Api");
Config.Set("setup-handler","QuantConnect.Lean.Engine.Setup.BacktestingSetupHandler");
Config.Set("result-handler","QuantConnect.Lean.Engine.Results.BacktestingResultHandler");
Config.Set("data-feed-handler","QuantConnect.Lean.Engine.DataFeeds.FileSystemDataFeed");
Config.Set("real-time-handler","QuantConnect.Lean.Engine.RealTime.BacktestingRealTimeHandler");
Config.Set("transaction-handler","QuantConnect.Lean.Engine.TransactionHandlers.BacktestingTransactionHandler");
Config.Set("data-provider","QuantConnect.Lean.Engine.DataFeeds.DefaultDataProvider");
using var systems=LeanEngineSystemHandlers.FromConfiguration(Composer.Instance);
systems.Initialize();
using var handlers=LeanEngineAlgorithmHandlers.FromConfiguration(Composer.Instance,false);
var job=systems.JobQueue.NextJob(out var assembly);
var manager=new AlgorithmManager(false, job);
systems.LeanManager.Initialize(systems,handlers,job,manager);
OS.Initialize();
new Engine(systems,handlers,false).Run(job,manager,assembly,WorkerThread.Instance);
Console.WriteLine($"Status={manager.State}, points={manager.DataPoints}");
return manager.State == AlgorithmStatus.Completed && manager.DataPoints>0 ? 0 : 1;

public class OrbDemo : QCAlgorithm
{
    private Symbol symbol;
    private decimal high;
    private bool bought;
    public override void Initialize()
    {
        SetStartDate(2026,3,10);
        SetEndDate(2026,3,10);
        SetCash(2200);
        SetBenchmark(_ => 0m);
        symbol=AddEquity("XYZ",Resolution.Minute,fillForward:false).Symbol;
    }
    public override void OnData(Slice data)
    {
        if (!data.Bars.TryGetValue(symbol,out var bar)) return;
        if(Time.TimeOfDay<=new TimeSpan(9,35,0)) high=Math.Max(high,bar.High);
        else if (!bought && high>0 && bar.Close>high)
        {
            MarketOrder(symbol,5);
            bought=true;
        }
        else if (Portfolio.Invested && Time.Hour==15 && Time.Minute>=55) Liquidate();
    }
}


