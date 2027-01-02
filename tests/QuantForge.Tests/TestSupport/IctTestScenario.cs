using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace QuantForge.Tests;

internal sealed class IctTestScenario : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "quantforge-ict-cli-" + Guid.NewGuid().ToString("N"));
    public string Config => Path.Combine(_directory, "options.json");
    public string Sessions => Path.Combine(_directory, "sessions.json");
    public string Partition => Path.Combine(_directory, "partition.json");
    public string Protocol => Path.Combine(_directory, "protocol.md");
    public string StatusManifest => Path.Combine(_directory, "status-manifest.json");
    public string StatusDirectory => Path.Combine(_directory, "status");
    public string Data => Path.Combine(_directory, "bars.csv");
    public string ExperimentManifest => Path.Combine(_directory, "experiment.json");

    private readonly string _contract;

    public IctTestScenario(bool gap, bool incident = false, string contract = "ESH3")
    {
        _contract = contract;
        var instrumentId = contract switch
        {
            "ESH1" => "5482",
            "ESM1" => "3853",
            "ESU1" => "1030",
            "ESZ1" => "8858",
            "ESH2" => "5782",
            "ESM2" => "3403",
            "ESU2" => "97042",
            "ESZ2" => "206323",
            "ESM3" => "95414",
            "ESU3" => "3445",
            "ESZ3" => "314863",
            "ESH4" => "17077",
            _ => "206299"
        };
        Directory.CreateDirectory(_directory);
        Directory.CreateDirectory(StatusDirectory);
        var first = DateTimeOffset.Parse("2023-01-29T23:00:00Z");
        var sessions = Enumerable.Range(0, 5).Select(i => new
        {
            tradingDate = first.AddDays(i + 1).ToString("yyyy-MM-dd"),
            openUtc = first.AddDays(i).ToString("yyyy-MM-ddTHH:mm:ssZ"),
            closeUtc = first.AddDays(i).AddHours(23).ToString("yyyy-MM-ddTHH:mm:ssZ"),
            scheduleKnownAtUtc = first.AddMinutes(-1).ToString("yyyy-MM-ddTHH:mm:ssZ"),
            startsWeek = i == 0,
            endsWeek = i == 4,
            breaks = Array.Empty<object>()
        }).ToArray();
        var text = new StringBuilder("open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume\r\n");
        for (var day = 0; day < 5; day++)
        for (var minute = 0; minute < 1380; minute++)
        {
            if (gap && day == 0 && minute == 1) continue;
            var open = first.AddDays(day).AddMinutes(minute);
            var end = open.AddMinutes(1);
            text.Append(open.ToString("yyyy-MM-ddTHH:mm:ssZ")).Append(',')
                .Append(end.ToString("yyyy-MM-ddTHH:mm:ssZ")).Append(',')
                .Append(end.ToString("yyyy-MM-ddTHH:mm:ssZ"))
                .Append(",100,100.25,99.75,100,10\r\n");
        }
        File.WriteAllText(Data, text.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Sessions, JsonSerializer.Serialize(sessions));
        File.WriteAllText(Config, "{\"initialUsd\":2200,\"riskBudgetUsd\":22,\"esMarginUsd\":10000," +
            "\"mesMarginUsd\":1000,\"esRoundTripFeeUsd\":4,\"mesRoundTripFeeUsd\":1," +
            "\"exitSlippageTicks\":1,\"riskLimits\":{\"dailyLossUsd\":22,\"weeklyLossUsd\":44,\"drawdownFraction\":0.05}}");
        File.WriteAllText(Protocol, "Protocole fictif de test.");
        File.WriteAllText(Partition, JsonSerializer.Serialize(new
        {
            format = "qf.ohlcv-csv.v1", instrument = $"CME:{contract}", rootSymbol = "ES", rawSymbol = contract,
            assetClass = "future", exchange = "CME", currency = "USD", priceUnit = "index_point",
            tickSize = "0.25", volumeUnit = "contracts", interval = "PT1M", source = "Databento", dataset = "GLBX.MDP3",
            instrumentId, adjustment = "none", availabilityAssumption = "bar_close_assumed_not_vendor_verified",
            sourceTimestamp = "minute_start_utc", publisherId = 1, rowCount = gap ? 6899 : 6900,
            startUtc = "2023-01-01T00:00:00Z", endUtc = "2023-03-01T00:00:00Z",
            normalizedSha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Data)))
        }));
        var status = new StringBuilder("ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol\r\n");
        for (var day = 0; day < 5; day++)
        {
            var open = first.AddDays(day);
            var close = open.AddHours(23);
            AppendStatus(status, open, "7", "1", "Y", contract, instrumentId);
            if (incident && day == 0) AppendStatus(status, open.AddMinutes(5), "1", "3", "N", contract, instrumentId);
            AppendStatus(status, close, "12", "1", "N", contract, instrumentId);
        }
        var statusPath = Path.Combine(StatusDirectory, contract + ".csv");
        File.WriteAllText(statusPath, status.ToString(), new UTF8Encoding(false));
        File.WriteAllText(StatusManifest, JsonSerializer.Serialize(new
        {
            source = "Databento GLBX.MDP3", statusCoverageAssumption = "AssumedCompleteStatusFeed",
            segments = new[] { new { contractId = contract, instrumentId,
                startUtc = "2023-01-01T00:00:00Z", endUtc = "2023-03-01T00:00:00Z",
                statusSha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(statusPath))) } }
        }));
    }

    private static void AppendStatus(
        StringBuilder text,
        DateTimeOffset instant,
        string action,
        string reason,
        string trading,
        string contract,
        string instrumentId
    ) {
        var stamp = instant.ToString("yyyy-MM-ddTHH:mm:ss");
        text.Append(stamp).Append(".000000010Z,").Append(stamp).Append(".000000000Z,18,1,")
            .Append(instrumentId).Append(',').Append(action).Append(',').Append(reason).Append(",0,")
            .Append(trading).Append(",Y,~,").Append(contract).Append("\r\n");
    }

    public string Definition(string? explicitContract = null, string? config = null) =>
        SyntheticDefinition.Write(_directory, "ICT", "Replay", config ?? Config, new
        {
            data = Data, sessions = Sessions, partitionManifest = Partition, statusManifest = StatusManifest,
            statusDirectory = StatusDirectory, contract = explicitContract ?? _contract
        }, Protocol);

    public string[] Arguments(string? explicitContract = null) =>
        ["experiment-run", Definition(explicitContract), "--manifest", ExperimentManifest];

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
