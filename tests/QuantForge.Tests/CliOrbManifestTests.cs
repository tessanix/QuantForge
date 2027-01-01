using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;
using Xunit;
using static QuantForge.Tests.ConsoleTestRunner;

namespace QuantForge.Tests;

public sealed class CliOrbManifestTests
{
    private static readonly string _root = FindRoot();

    [Theory]
    [InlineData("simulate")]
    [InlineData("backtest")]
    public async Task OrbExperimentPreservesOutputAndCapturesInputs(string command)
    {
        using var sample = new SyntheticExperiment(command);
        var plain = await Run(sample.Arguments);
        Assert.Equal(0, plain.ExitCode);
        Assert.NotEmpty(plain.Stdout);

        var captured = await Run([.. sample.Arguments, "--manifest", sample.Manifest]);
        Assert.Equal(0, captured.ExitCode);
        Assert.Equal(plain.Stdout, captured.Stdout);
        using var manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(sample.Manifest));
        var root = manifest.RootElement;
        Assert.Equal(command, root.GetProperty("experiment").GetString());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(captured.Stdout))).ToLowerInvariant(),
            root.GetProperty("reportSha256").GetString());
        var inputs = root.GetProperty("inputs").EnumerateArray().ToArray();
        var roles = inputs.Select(item => item.GetProperty("role").GetString()).ToArray();
        Assert.Contains("config", roles);
        Assert.Contains("protocol", roles);
        Assert.Contains(command == "simulate" ? "scenario" : "options", roles);
        if (command == "backtest") Assert.Contains("data", roles);
        foreach (var role in new[] { "consoleAssembly", "applicationAssembly", "coreAssembly", "backtestingAssembly", "infrastructureAssembly" })
            Assert.Contains(role, roles);
        var source = root.GetProperty("sourceIdentity");
        Assert.Equal(64, source.GetProperty("sourceSha256").GetString()!.Length);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(sample.Protocol))).ToLowerInvariant(),
            source.GetProperty("protocol").GetProperty("sha256").GetString());
        Assert.Contains(source.GetProperty("files").EnumerateArray(),
            item => item.GetProperty("path").GetString() == "src/QuantForge.Console/Program.cs");
        var sourceSnapshot = source.Deserialize<ExperimentSourceSnapshot>(new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("Identité source absente.");
        ExperimentSourceIdentity.Verify(sourceSnapshot);

        var original = await File.ReadAllBytesAsync(sample.Manifest);
        var duplicate = await Run([.. sample.Arguments, "--manifest", sample.Manifest]);
        Assert.Equal(1, duplicate.ExitCode);
        Assert.Empty(duplicate.Stdout);
        Assert.Equal(original, await File.ReadAllBytesAsync(sample.Manifest));

        var fingerprints = root.GetProperty("inputs").Deserialize<ExperimentFileFingerprint[]>(new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("Entrées absentes.");
        ExperimentFileManifest.Verify(fingerprints);
        await File.AppendAllTextAsync(sample.Input, " ");
        Assert.Throws<InvalidDataException>(() => ExperimentFileManifest.Verify(fingerprints));
        await File.AppendAllTextAsync(sample.Protocol, " ");
        Assert.Throws<InvalidDataException>(() => ExperimentSourceIdentity.Verify(sourceSnapshot));
    }

    [Fact]
    public async Task MissingProtocolDoesNotProduceManifestOrReport()
    {
        using var sample = new SyntheticExperiment("simulate");
        File.Delete(sample.Protocol);
        var result = await Run([.. sample.Arguments, "--manifest", sample.Manifest]);
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.False(File.Exists(sample.Manifest));
    }

    [Fact]
    public async Task ManifestRejectsProtocolOverride()
    {
        using var sample = new SyntheticExperiment("simulate");
        var result = await Run([.. sample.Arguments, "--manifest", sample.Manifest, "--protocol", "other.md"]);
        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.False(File.Exists(sample.Manifest));
    }

    [Fact]
    public async Task AnnualReplayCapturesMonthlyCacheAndRejectsTampering()
    {
        using var sample = new SyntheticExperiment("backtest");
        var cacheRoot = Path.Combine(sample.DirectoryPath, "cache");
        Directory.CreateDirectory(cacheRoot);
        var cachePath = Path.Combine(cacheRoot, "AAA-202303.json");
        var bars = new List<AlpacaBar>();
        foreach (var date in UsEquities2023.Sessions(3))
        {
            var clock = new SessionClock(date, UsEquities2023.Schedule(date).CloseNewYork);
            for (var start = clock.OpenUtc; start < clock.CloseUtc; start = start.AddMinutes(1))
                bars.Add(start < clock.OpenUtc.AddMinutes(5)
                    ? new AlpacaBar(start, 98, 99, 96, 99, 6000)
                    : new AlpacaBar(start, 100, 100, 100, 100, 6000));
        }
        await File.WriteAllTextAsync(cachePath, AlpacaBarJson.Format(bars));
        var cacheSha = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(cachePath))).ToLowerInvariant();
        await File.WriteAllTextAsync(cachePath + ".meta.json", JsonSerializer.Serialize(new
        {
            symbol = "AAA", feed = "sip", adjustment = "raw", timeframe = "1Min",
            start = "2023-03-01T05:00:00Z", endExclusive = "2023-04-01T04:00:00Z", sha256 = cacheSha
        }));
        var universe = Path.Combine(sample.DirectoryPath, "universe.json");
        await File.WriteAllTextAsync(universe, JsonSerializer.Serialize(new { symbols = new[] { "AAA" }, firstMonth = 3, lastMonth = 3 }));
        var config = Path.Combine(sample.DirectoryPath, "config.json");
        var options = Path.Combine(sample.DirectoryPath, "options.json");
        var definition = SyntheticDefinition.Write(sample.DirectoryPath, "ORB", "Replay2023", config,
            new { options, universe, directory = cacheRoot }, sample.Protocol);
        string[] arguments = ["experiment-run", definition];

        var result = await Run([.. arguments, "--manifest", sample.Manifest]);
        Assert.Equal(0, result.ExitCode);
        using var manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(sample.Manifest));
        var roles = manifest.RootElement.GetProperty("inputs").EnumerateArray().Select(item => item.GetProperty("role").GetString()).ToArray();
        Assert.Contains("cache:AAA:03", roles);
        Assert.Contains("cacheMeta:AAA:03", roles);
        Assert.Contains("universe", roles);

        await File.AppendAllTextAsync(cachePath, " ");
        var refusedPath = Path.Combine(sample.DirectoryPath, "refused.json");
        var refused = await Run([.. arguments, "--manifest", refusedPath]);
        Assert.Equal(1, refused.ExitCode);
        Assert.Empty(refused.Stdout);
        Assert.False(File.Exists(refusedPath));
    }

    private sealed class SyntheticExperiment : IDisposable
    {
        public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "qf-orb-manifest-" + Guid.NewGuid().ToString("N"));
        public string Manifest => Path.Combine(DirectoryPath, "manifest.json");
        public string Protocol => Path.Combine(DirectoryPath, "protocol.md");
        public string Input { get; }
        public string[] Arguments { get; }

        public SyntheticExperiment(string command)
        {
            Directory.CreateDirectory(DirectoryPath);
            var config = Copy("configs/orb/strategyProfiles/orb-v1.json", "config.json");
            Copy("docs/protocoles/orb/historique-synthetique.md", "protocol.md");
            if (command == "simulate")
            {
                Input = Copy("configs/examples/orb/session-demo.json", "session.json");
                Arguments = ["experiment-run", SyntheticDefinition.Write(DirectoryPath, "ORB", "Session", config,
                    new { scenario = Input }, Protocol)];
            }
            else
            {
                var options = Copy("configs/examples/orb/backtest-demo.json", "options.json");
                Input = Copy("configs/examples/orb/history-demo.csv", "history.csv");
                Arguments = ["experiment-run", SyntheticDefinition.Write(DirectoryPath, "ORB", "Backtest", config,
                    new { options, data = Input }, Protocol)];
            }
        }

        private string Copy(string relativePath, string name)
        {
            var destination = Path.Combine(DirectoryPath, name);
            File.Copy(Path.Combine(_root, relativePath), destination);
            return destination;
        }

        public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
    }
}
