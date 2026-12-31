using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class CliIctReplayTests
{
    [Fact]
    public async Task SyntheticWeekIsCompleteAndManifestCapturesInputs()
    {
        using var sample = new Sample(gap: false);
        var result = await Run(sample.Arguments());
        Assert.Equal(0, result.ExitCode);
        using var report = JsonDocument.Parse(result.Output);
        Assert.True(report.RootElement.GetProperty("complete").GetBoolean());
        Assert.Equal("Hypothetical", report.RootElement.GetProperty("calendarBasis").GetString());
        Assert.Equal("ESH3", report.RootElement.GetProperty("expiryId").GetString());
        Assert.Equal("RetrospectivePreflight", report.RootElement.GetProperty("statusEvidence").GetString());
        Assert.Equal("AssumedCompleteStatusFeed", report.RootElement.GetProperty("statusCoverageAssumption").GetString());
        Assert.Equal(JsonValueKind.Null, report.RootElement.GetProperty("stop").ValueKind);
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(sample.ExperimentManifest));
        var root = manifest.RootElement;
        Assert.Equal("ict-replay", root.GetProperty("experiment").GetString());
        var roles = root.GetProperty("inputs").EnumerateArray().Select(p => p.GetProperty("role").GetString()).ToArray();
        foreach (var role in new[] { "config", "data", "sessions", "partitionManifest", "statusManifest", "statusData", "protocol",
                     "consoleAssembly", "coreAssembly", "backtestingAssembly", "infrastructureAssembly" })
            Assert.Contains(role, roles);
        Assert.Equal(Hash(Encoding.UTF8.GetBytes(result.Output)), root.GetProperty("reportSha256").GetString());
        Assert.True(root.TryGetProperty("sourceIdentity", out _));
        var duplicate = await Run(sample.Arguments());
        Assert.Equal(1, duplicate.ExitCode);
        Assert.Empty(duplicate.Output);
    }

    [Fact]
    public async Task MissingMinuteProducesIncompleteReportAndManifest()
    {
        using var sample = new Sample(gap: true);
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.True(!string.IsNullOrEmpty(result.Output), result.Error);
        using var report = JsonDocument.Parse(result.Output);
        Assert.False(report.RootElement.GetProperty("complete").GetBoolean());
        Assert.Equal("Hypothetical", report.RootElement.GetProperty("calendarBasis").GetString());
        Assert.False(report.RootElement.GetProperty("result").GetProperty("complete").GetBoolean());
        var stop = report.RootElement.GetProperty("stop");
        Assert.True(stop.GetProperty("atUtcIsEstimated").GetBoolean());
        Assert.Equal(DateTimeOffset.Parse("2023-01-29T23:01:00Z"), stop.GetProperty("atUtc").GetDateTimeOffset());
        Assert.Contains("manquante", stop.GetProperty("reason").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(sample.ExperimentManifest));
    }

    [Fact]
    public async Task UnscheduledInterruptionIsRejectedBeforeReplay()
    {
        using var sample = new Sample(gap: false, incident: true);
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("Interruption", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    [Fact]
    public async Task StatusInstrumentMismatchIsRejectedBeforeReplay()
    {
        using var sample = new Sample(gap: false);
        var text = await File.ReadAllTextAsync(sample.StatusManifest);
        await File.WriteAllTextAsync(sample.StatusManifest, text.Replace("206299", "1", StringComparison.Ordinal));
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("identité", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    [Fact]
    public async Task ChangedPartitionIsRejectedBeforeReportOrManifest()
    {
        using var sample = new Sample(gap: false);
        await File.AppendAllTextAsync(sample.Data, "\n");
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("Empreinte", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    [Fact]
    public async Task ExplicitEsm3CapturesCorrectStatusAndExpiry()
    {
        using var sample = new Sample(gap: false, contract: "ESM3");
        var result = await Run(sample.Arguments());
        Assert.True(result.ExitCode == 0, result.Error);
        using var report = JsonDocument.Parse(result.Output);
        Assert.True(report.RootElement.GetProperty("complete").GetBoolean());
        Assert.Equal("ESM3", report.RootElement.GetProperty("expiryId").GetString());
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(sample.ExperimentManifest));
        var status = manifest.RootElement.GetProperty("inputs").EnumerateArray()
            .Single(p => p.GetProperty("role").GetString() == "statusData");
        Assert.Equal("ESM3.csv", Path.GetFileName(status.GetProperty("path").GetString()));
    }

    [Fact]
    public async Task Esm3RejectsMismatchedPartitionAndStatusIdentity()
    {
        using var partition = new Sample(gap: false, contract: "ESM3");
        var partitionText = await File.ReadAllTextAsync(partition.Partition);
        await File.WriteAllTextAsync(partition.Partition, partitionText.Replace("95414", "206299", StringComparison.Ordinal));
        var wrongPartition = await Run(partition.Arguments());
        Assert.Equal(1, wrongPartition.ExitCode);
        Assert.Empty(wrongPartition.Output);
        Assert.Contains("identité", wrongPartition.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(partition.ExperimentManifest));

        using var status = new Sample(gap: false, contract: "ESM3");
        var statusText = await File.ReadAllTextAsync(status.StatusManifest);
        await File.WriteAllTextAsync(status.StatusManifest, statusText.Replace("95414", "206299", StringComparison.Ordinal));
        var wrongStatus = await Run(status.Arguments());
        Assert.Equal(1, wrongStatus.ExitCode);
        Assert.Empty(wrongStatus.Output);
        Assert.Contains("identité", wrongStatus.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(status.ExperimentManifest));
    }

    [Fact]
    public async Task UnsupportedContractIsRejectedBeforeManifestOrReplay()
    {
        using var sample = new Sample(gap: false);
        var result = await Run(sample.Arguments("ESU3"));
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("Échéance", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static async Task<(int ExitCode, string Output, string Error)> Run(string[] arguments)
    {
        var root = FindRoot();
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name
            ?? throw new InvalidOperationException("Configuration absente.");
        var assembly = Path.Combine(root, "src", "QuantForge.Console", "bin", configuration, "net10.0", "QuantForge.Console.dll");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.ArgumentList.Add(assembly);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Console non démarrée.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        return (process.ExitCode, await output, await error);
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "QuantForge.slnx"))) return directory.FullName;
        throw new DirectoryNotFoundException("Racine QuantForge introuvable.");
    }

    private sealed class Sample : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "quantforge-ict-cli-" + Guid.NewGuid().ToString("N"));
        private string Config => Path.Combine(_directory, "options.json");
        private string Sessions => Path.Combine(_directory, "sessions.json");
        public string Partition => Path.Combine(_directory, "partition.json");
        private string Protocol => Path.Combine(_directory, "protocol.md");
        public string StatusManifest => Path.Combine(_directory, "status-manifest.json");
        private string StatusDirectory => Path.Combine(_directory, "status");
        public string Data => Path.Combine(_directory, "bars.csv");
        public string ExperimentManifest => Path.Combine(_directory, "experiment.json");

        private readonly string _contract;

        public Sample(bool gap, bool incident = false, string contract = "ESH3")
        {
            _contract = contract;
            var instrumentId = contract == "ESM3" ? "95414" : "206299";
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
                normalizedSha256 = Hash(File.ReadAllBytes(Data))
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
                    statusSha256 = Hash(File.ReadAllBytes(statusPath)) } }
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

        public string[] Arguments(string? explicitContract = null)
        {
            var args = new List<string> { "ict-replay", Config, Data, Sessions, Partition, StatusManifest, StatusDirectory };
            if (explicitContract is not null || _contract != "ESH3") args.Add(explicitContract ?? _contract);
            args.AddRange(["--manifest", ExperimentManifest, "--protocol", Protocol]);
            return args.ToArray();
        }

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
