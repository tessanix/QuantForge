using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

internal static class IctReportAssertions
{
    public static ReportMetrics MatchIndividual(string stdout, CampaignRow row, JsonObject evidence)
    {
        var trace = Convert.FromBase64String(evidence["trace"]!.GetValue<string>());
        Assert.Equal(Encoding.UTF8.GetBytes(stdout), trace);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(trace)), row.ReportSha256);
        using var report = JsonDocument.Parse(stdout);
        var reference = Assert.Single(ReportMetrics.Read("ict-replay", report.RootElement));
        var metrics = Assert.IsType<ReportMetrics>(row.Metrics);
        Assert.Equal(reference, metrics with { Scenario = null });
        return metrics;
    }
}
