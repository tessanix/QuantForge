using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace QuantForge.Tests;

public sealed class CliDiagnosticCompleteTests
{
    [Fact]
    public async Task ResolvedReplayAcceptsSyntheticEvidenceThenRejectsAlteredSource()
    {
        using var sample = new SyntheticData();
        var first = await Run(sample.Arguments());
        Assert.Equal(0, first.ExitCode);
        using var report = JsonDocument.Parse(first.Output);
        var root = report.RootElement;
        Assert.Single(root.GetProperty("resolvedEvidence").EnumerateArray());
        var replay = root.GetProperty("replay");
        Assert.Equal("ResolvedFlatOnly", replay.GetProperty("intraminuteStatusPolicy").GetString());
        Assert.Single(replay.GetProperty("resolvedInterruptions").EnumerateArray());
        Assert.Empty(replay.GetProperty("trades").EnumerateArray());

        var withManifest = await Run([.. sample.Arguments(), "--manifest", sample.ExperimentManifestPath]);
        Assert.Equal(0, withManifest.ExitCode);
        Assert.Equal(first.Output, withManifest.Output);
        var manifestBytes = await File.ReadAllBytesAsync(sample.ExperimentManifestPath);
        using var manifest = JsonDocument.Parse(manifestBytes);
        var manifestRoot = manifest.RootElement;
        Assert.Equal("qf.experiment.v1", manifestRoot.GetProperty("version").GetString());
        Assert.Equal("ichimoku-csv-v1-resolved", manifestRoot.GetProperty("experiment").GetString());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(withManifest.Output))).ToLowerInvariant(), manifestRoot.GetProperty("reportSha256").GetString());
        var roles = manifestRoot.GetProperty("inputs").EnumerateArray().Select(item => item.GetProperty("role").GetString()).ToArray();
        Assert.Equal(13, roles.Length);
        Assert.Contains("status:ESH2", roles);
        Assert.Contains("partitionManifest:ESH2", roles);
        Assert.Contains("normalized:ESH2", roles);
        Assert.Contains("raw:ESH2", roles);
        var existing = await Run([.. sample.Arguments(), "--manifest", sample.ExperimentManifestPath]);
        Assert.Equal(1, existing.ExitCode);
        Assert.Empty(existing.Output);
        Assert.Equal(manifestBytes, await File.ReadAllBytesAsync(sample.ExperimentManifestPath));

        await File.AppendAllTextAsync(sample.RawPath, "tampered");
        var second = await Run(sample.Arguments());
        Assert.Equal(1, second.ExitCode);
        Assert.Empty(second.Output);
        Assert.Contains("Empreinte OHLCV incorrecte", second.Error);
    }

    private static async Task<(int ExitCode, string Output, string Error)> Run(string[] arguments)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        var configuration = directory.Parent?.Name ?? throw new InvalidOperationException();
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "QuantForge.slnx"))) directory = directory.Parent;
        var root = directory?.FullName ?? throw new DirectoryNotFoundException();
        var assembly = Path.Combine(root, "src", "QuantForge.Console", "bin", configuration, "net10.0", "QuantForge.Console.dll");
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(assembly);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(entireProcessTree: true); throw; }
        return (process.ExitCode, await output, await error);
    }

    private sealed class SyntheticData : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "qf-cli-complete-" + Guid.NewGuid().ToString("N"));
        public string RawPath => Path.Combine(_root, "raw", "ESH2.csv");
        public string ExperimentManifestPath => Path.Combine(_root, "experiment.json");
        private string NormalRoot => Path.Combine(_root, "normalized");
        private string StatusRoot => Path.Combine(_root, "status");
        private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        private static string Stamp(DateTimeOffset value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
        private static void Write(string path, string content) => File.WriteAllText(path, content, new UTF8Encoding(false));
        private void Json(string name, object value) => Write(Path.Combine(_root, name), JsonSerializer.Serialize(value));

        public SyntheticData()
        {
            Directory.CreateDirectory(Path.Combine(NormalRoot, "ESH2"));
            Directory.CreateDirectory(Path.Combine(_root, "raw"));
            Directory.CreateDirectory(StatusRoot);
            var start = new DateTimeOffset(2022, 1, 3, 20, 0, 0, TimeSpan.Zero);
            var next = start.AddDays(1);
            var sessions = new[] { start, next }.Select(open => new { openUtc = Stamp(open), closeUtc = Stamp(open.AddMinutes(61)), liquidationBarStartUtc = Stamp(open.AddMinutes(40)), scheduleKnownAtUtc = "2022-01-01T00:00:00Z" }).ToArray();
            var roll = new[] { new { contractId = "ESH2", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(61)), knownAtUtc = "2022-01-01T00:00:00Z" } };
            Json("sessions.json", sessions);
            Json("rolls.json", roll);
            Json("options.json", new { initialUsd = 50000, riskBudgetUsd = 100, esMarginUsd = 10000, mesMarginUsd = 1000, esRoundTripFeeUsd = 4, mesRoundTripFeeUsd = 1, exitSlippageTicks = 1, strategyZoneId = "UTC" });
            var raw = new List<string> { "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol" };
            var bars = new List<string> { "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume" };
            foreach (var open in new[] { start, next })
                for (var index = 0; index < 61; index++)
                {
                    var time = open.AddMinutes(index);
                    const string values = "100.000000000,100.250000000,99.750000000,100.000000000,10";
                    raw.Add($"{Stamp(time)[..^1]}.000000000Z,33,1,1,{values},ESH2");
                    bars.Add($"{Stamp(time)},{Stamp(time.AddMinutes(1))},{Stamp(time.AddMinutes(1))},{values}");
                }
            var rawText = string.Join("\r\n", raw) + "\r\n";
            var barsText = string.Join("\r\n", bars) + "\r\n";
            Write(RawPath, rawText);
            Write(Path.Combine(NormalRoot, "ESH2", "ohlcv-1m.csv"), barsText);
            Write(Path.Combine(_root, "bars.csv"), barsText);
            var manifest = new { format = "qf.ohlcv-csv.v1", instrument = "CME:ESH2", rootSymbol = "ES", rawSymbol = "ESH2", assetClass = "future", exchange = "CME", currency = "USD", priceUnit = "index_point", tickSize = "0.25", volumeUnit = "contracts", interval = "PT1M", source = "Databento", dataset = "GLBX.MDP3", publisherId = 1, instrumentId = "1", adjustment = "none", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(61)), availabilityAssumption = "bar_close_assumed_not_vendor_verified", sourceTimestamp = "minute_start_utc", sourceSha256 = Hash(rawText), normalizedSha256 = Hash(barsText), rowCount = 122, conversion = "normaliser-databento-es-v1" };
            Write(Path.Combine(NormalRoot, "ESH2", "manifest.json"), JsonSerializer.Serialize(manifest));
            var statuses = new List<string> { "ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol" };
            foreach (var open in new[] { start, next })
            {
                var date = open.ToString("yyyy-MM-dd");
                statuses.Add($"{date}T20:00:00.000000001Z,{date}T20:00:00.000000000Z,18,1,1,7,1,0,Y,Y,~,ESH2");
                if (open == start)
                {
                    statuses.Add($"{date}T20:10:10.000000001Z,{date}T20:10:10.000000000Z,18,1,1,1,3,0,N,Y,~,ESH2");
                    statuses.Add($"{date}T20:10:20.000000001Z,{date}T20:10:20.000000000Z,18,1,1,7,3,0,Y,Y,~,ESH2");
                }
                statuses.Add($"{date}T21:01:00.000000001Z,{date}T21:01:00.000000000Z,18,1,1,12,1,0,N,Y,~,ESH2");
            }
            var statusText = string.Join("\r\n", statuses) + "\r\n";
            Write(Path.Combine(StatusRoot, "ESH2.csv"), statusText);
            Json("status.json", new { source = "Databento GLBX.MDP3", statusCoverageAssumption = "AssumedCompleteStatusFeed", segments = new[] { new { contractId = "ESH2", instrumentId = "1", startUtc = Stamp(start), endUtc = Stamp(next.AddMinutes(62)), statusSha256 = Hash(statusText) } } });
        }

        public string[] Arguments() => ["ichimoku-csv-v1-resolved", Path.Combine(_root, "options.json"), Path.Combine(_root, "bars.csv"), Path.Combine(_root, "sessions.json"), Path.Combine(_root, "rolls.json"), StatusRoot, Path.Combine(_root, "status.json"), "AssumedCompleteSourceNoTrades", NormalRoot, Path.Combine(_root, "raw")];
        public void Dispose() => Directory.Delete(_root, recursive: true);
    }
}
