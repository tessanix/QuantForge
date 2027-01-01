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
        using var sample = new IctTestScenario(gap: false);
        var result = await Run(sample.Arguments());
        Assert.Equal(0, result.ExitCode);
        using var report = JsonDocument.Parse(result.Stdout);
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
                     "consoleAssembly", "applicationAssembly", "coreAssembly", "backtestingAssembly", "infrastructureAssembly" })
            Assert.Contains(role, roles);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(result.Stdout))), root.GetProperty("reportSha256").GetString());
        Assert.True(root.TryGetProperty("sourceIdentity", out _));
        var duplicate = await Run(sample.Arguments());
        Assert.Equal(1, duplicate.ExitCode);
        Assert.Empty(duplicate.Stdout);
    }

    [Fact]
    public async Task MissingMinuteProducesIncompleteReportAndManifest()
    {
        using var sample = new IctTestScenario(gap: true);
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.True(!string.IsNullOrEmpty(result.Stdout), result.Stderr);
        using var report = JsonDocument.Parse(result.Stdout);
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
    public async Task ExploratoryModeReportsAnInternalGapAndKeepsTheCalendar()
    {
        using var sample = new IctTestScenario(gap: true);
        var config = await File.ReadAllTextAsync(sample.Config);
        await File.WriteAllTextAsync(sample.Config, config.Insert(1, "\"allowMissingMinutes\":true,"));
        var result = await Run(sample.Arguments());
        Assert.True(result.ExitCode == 0, result.Stderr);
        using var report = JsonDocument.Parse(result.Stdout);
        var replay = report.RootElement.GetProperty("result");
        Assert.True(replay.GetProperty("complete").GetBoolean());
        Assert.Equal(5, replay.GetProperty("sessions").GetArrayLength());
        var gap = Assert.Single(replay.GetProperty("missingMinuteGaps").EnumerateArray());
        Assert.Equal(DateTimeOffset.Parse("2023-01-29T23:01:00Z"), gap.GetProperty("startUtc").GetDateTimeOffset());
        Assert.Equal(DateTimeOffset.Parse("2023-01-29T23:02:00Z"), gap.GetProperty("resumedAtUtc").GetDateTimeOffset());
        Assert.False(gap.GetProperty("positionOpen").GetBoolean());
        Assert.Empty(replay.GetProperty("events").EnumerateArray());
    }

    [Fact]
    public async Task UnscheduledInterruptionIsRejectedBeforeReplay()
    {
        using var sample = new IctTestScenario(gap: false, incident: true);
        await AssertRejected(sample, "Interruption");
    }

    [Fact]
    public async Task StatusInstrumentMismatchIsRejectedBeforeReplay()
    {
        using var sample = new IctTestScenario(gap: false);
        var text = await File.ReadAllTextAsync(sample.StatusManifest);
        await File.WriteAllTextAsync(sample.StatusManifest, text.Replace("206299", "1", StringComparison.Ordinal));
        await AssertRejected(sample, "identité");
    }

    [Fact]
    public async Task ChangedPartitionIsRejectedBeforeReportOrManifest()
    {
        using var sample = new IctTestScenario(gap: false);
        await File.AppendAllTextAsync(sample.Data, "\n");
        await AssertRejected(sample, "Empreinte");
    }

    [Theory]
    [InlineData("ESH1")]
    [InlineData("ESM1")]
    [InlineData("ESU1")]
    [InlineData("ESZ1")]
    [InlineData("ESH2")]
    [InlineData("ESM2")]
    [InlineData("ESU2")]
    [InlineData("ESZ2")]
    [InlineData("ESM3")]
    [InlineData("ESU3")]
    [InlineData("ESZ3")]
    [InlineData("ESH4")]
    public async Task ExplicitContractCapturesCorrectStatusAndExpiry(string contract)
    {
        using var sample = new IctTestScenario(gap: false, contract: contract);
        var result = await Run(sample.Arguments());
        Assert.True(result.ExitCode == 0, result.Stderr);
        using var report = JsonDocument.Parse(result.Stdout);
        Assert.True(report.RootElement.GetProperty("complete").GetBoolean());
        Assert.Equal(contract, report.RootElement.GetProperty("expiryId").GetString());
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(sample.ExperimentManifest));
        var status = manifest.RootElement.GetProperty("inputs").EnumerateArray()
            .Single(p => p.GetProperty("role").GetString() == "statusData");
        Assert.Equal(contract + ".csv", Path.GetFileName(status.GetProperty("path").GetString()));
    }

    [Theory]
    [InlineData("ESH1", "5482")]
    [InlineData("ESM1", "3853")]
    [InlineData("ESU1", "1030")]
    [InlineData("ESZ1", "8858")]
    [InlineData("ESH2", "5782")]
    [InlineData("ESM2", "3403")]
    [InlineData("ESU2", "97042")]
    [InlineData("ESZ2", "206323")]
    [InlineData("ESM3", "95414")]
    [InlineData("ESU3", "3445")]
    [InlineData("ESZ3", "314863")]
    [InlineData("ESH4", "17077")]
    public async Task ContractRejectsMismatchedPartitionAndStatusIdentity(string contract, string instrumentId)
    {
        using var partition = new IctTestScenario(gap: false, contract: contract);
        var partitionText = await File.ReadAllTextAsync(partition.Partition);
        await File.WriteAllTextAsync(partition.Partition, partitionText.Replace(instrumentId, "206299", StringComparison.Ordinal));
        var wrongPartition = await Run(partition.Arguments());
        Assert.Equal(1, wrongPartition.ExitCode);
        Assert.Empty(wrongPartition.Stdout);
        Assert.Contains("identité", wrongPartition.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(partition.ExperimentManifest));

        using var status = new IctTestScenario(gap: false, contract: contract);
        var statusText = await File.ReadAllTextAsync(status.StatusManifest);
        await File.WriteAllTextAsync(status.StatusManifest, statusText.Replace(instrumentId, "206299", StringComparison.Ordinal));
        var wrongStatus = await Run(status.Arguments());
        Assert.Equal(1, wrongStatus.ExitCode);
        Assert.Empty(wrongStatus.Stdout);
        Assert.Contains("identité", wrongStatus.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(status.ExperimentManifest));
    }

    [Fact]
    public async Task UnsupportedContractIsRejectedBeforeManifestOrReplay()
    {
        using var sample = new IctTestScenario(gap: false);
        var result = await Run(sample.Arguments("ESX3"));
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains("Échéance", result.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    private static async Task AssertRejected(IctTestScenario sample, string reason)
    {
        var result = await Run(sample.Arguments());
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Stdout);
        Assert.Contains(reason, result.Stderr, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(sample.ExperimentManifest));
    }

    private static Task<ConsoleTestRunner.CommandResult> Run(string[] arguments) =>
        ConsoleTestRunner.RunWithTimeout(TimeSpan.FromSeconds(60), arguments);
}
