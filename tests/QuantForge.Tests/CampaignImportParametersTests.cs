using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class CampaignImportParametersTests : IDisposable
{
    private const string Profile = """{"riskBudgetUsd":55,"riskLimits":{"drawdownLimitEnabled":false}}""";
    private readonly TemporaryWorkspace _temp = new("qf-import-");

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("configs")]
    [InlineData("configs/ict/strategyProfiles")]
    public async Task ResolvesOldNamesOnlyWhenLengthAndHashMatch(string directory)
    {
        WriteProfile(directory, Profile);
        WriteProfile("configs/other", Profile.Replace("55", "22"));
        WriteReport(@"C:\other\config.json", Profile);

        var result = await Import();
        Assert.Empty(result.Stderr);
        Assert.Equal(55m, result.Row.RiskBudgetUsd);
        Assert.False(result.Row.DrawdownLimitEnabled);
    }

    [Theory]
    [InlineData("missing", "absent")]
    [InlineData("duplicate", "Plusieurs")]
    [InlineData("stale", "empreinte")]
    [InlineData("invalid", "inconnus")]
    [InlineData("limits", "riskLimits")]
    [InlineData("risk", "inconnus")]
    public async Task UnresolvedParametersKeepMetricsAndWarn(string scenario, string message)
    {
        var content = scenario switch
        {
            "invalid" => "{",
            "limits" => """{"riskBudgetUsd":55,"riskLimits":[]}""",
            "risk" => Profile.Replace("false", "123"),
            _ => Profile
        };
        WriteProfile("outside", content);
        WriteReport(_temp.PathFor("outside/config.json"), content);
        if (scenario != "missing")
            WriteProfile("configs/a", scenario == "stale" ? content.Replace("55", "22") : content);
        if (scenario == "duplicate") WriteProfile("configs/b", content);

        var result = await Import();
        Assert.Contains(message, result.Stderr);
        Assert.Null(result.Row.RiskBudgetUsd);
        Assert.Null(result.Row.DrawdownLimitEnabled);
        Assert.Empty(CampaignStore.ReadEvidence(_temp.PathFor("output"), 1)["parameters"]!.AsObject());
    }

    private void WriteProfile(string directory, string content)
    {
        var folder = Directory.CreateDirectory(_temp.PathFor(directory));
        File.WriteAllText(Path.Combine(folder.FullName, "config.json"), content);
    }

    private void WriteReport(string path, string content)
    {
        var input = Encoding.UTF8.GetBytes(content);
        var report = """{"date":"2023-01-03","trades":[],"netUsd":0,"openRiskEur":0}"""u8.ToArray();
        var manifest = new ExperimentManifestDocument("qf.experiment.v1", "simulate", DateTimeOffset.UnixEpoch, "test",
            [new("config", path, input.Length, Convert.ToHexString(SHA256.HashData(input)))],
            report.Length, Convert.ToHexString(SHA256.HashData(report)));
        var folder = Directory.CreateDirectory(_temp.PathFor("input"));
        File.WriteAllBytes(Path.Combine(folder.FullName, "case.json"), report);
        File.WriteAllText(Path.Combine(folder.FullName, "case.manifest.json"),
            JsonSerializer.Serialize(manifest, JsonSerializerOptions.Web));
    }

    private async Task<(CampaignRow Row, string Stderr)> Import()
    {
        var result = await ConsoleTestRunner.RunFrom(_temp.PathFor("."), "campaign-import", "input", "output");
        Assert.True(result.ExitCode == 0, result.Stderr);
        var row = Assert.Single(CampaignStore.Read(_temp.PathFor("output")));
        Assert.Equal("Complete", row.Status);
        Assert.Equal(0m, row.Metrics!.NetUsd);
        return (row, result.Stderr);
    }
}
