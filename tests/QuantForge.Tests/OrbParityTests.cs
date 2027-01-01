using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class OrbParityTests
{
    // Sorties individuelles figées avant l'adaptateur selon docs/protocoles/orb/protocole-orb-grille-v1.md.
    // SHA-256 du rapport UTF-8 complet, saut final inclus, avec CRLF ramené à LF.
    private static readonly (int Ticks, decimal Volume, string Sha256)[] _references =
    [
        (1, 1m, "7c45d3cb45211759cab166241f5c527f37e99c7bbcc30af7209c397aaf90c021"),
        (1, 1.25m, "e2754fc73bb515c02706aa95be3af429d4b975541d102c25786c171902330ff6"),
        (1, 1.5m, "2a0742f9f5c795120702016f469990e216b22402f2d8b014f6c6dac0e6407cfe"),
        (2, 1m, "caf1fa71a32f3ba9c76cd68e8c174b604f6e4c6c75a12ed1292a6588ef6db478"),
        (2, 1.25m, "680ad314e3b98d2c8686e47d1879d14a93d62654c36e631b9abf89647a105c30"),
        (2, 1.5m, "7df3522ddaa76305d42ef57cf3e53122282d2344a38876b0fa6ca1b6d3e212ff"),
        (3, 1m, "50c9a1373e47947e192cbe50be5e781988927db520162dc2d4564ad8b21df2ff"),
        (3, 1.25m, "41a2a9b626bcb019170b26cd6690017f028b0822c701532c38572826c706d39c"),
        (3, 1.5m, "78be89c5396d0ecb64c970e910e71acc80863c9804ed2ecd4693e297645237c0")
    ];

    [Fact]
    public async Task GridMatchesEveryFrozenIndividualReportIncludingEventsAndSessionBalances()
    {
        var temp = Directory.CreateTempSubdirectory("quantforge-orb-parity-");
        try
        {
            var directory = Path.Combine(temp.FullName, "grid");
            var grid = await ConsoleTestRunner.Run("explore", "configs/examples/orb/orb-grid-demo.json", directory);
            Assert.True(grid.ExitCode == 0, grid.Stderr);
            var rows = CampaignStore.Read(directory).ToArray();
            Assert.Equal(_references.Length, rows.Length);

            var config = Path.Combine(temp.FullName, "individual.json");
            var strategy = JsonNode.Parse(File.ReadAllText(Path.Combine(ConsoleTestRunner.FindRoot(), "configs/orb/strategyProfiles/orb-v1.json")))!;
            var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
            for (var i = 0; i < _references.Length; i++)
            {
                var (ticks, volume, sha256) = _references[i];
                strategy["triggerTicks"] = ticks;
                strategy["minimumRelativeVolume"] = volume;
                File.WriteAllText(config, strategy.ToJsonString());
                var definition = SyntheticDefinition.Write(temp.FullName, "ORB", "Backtest", config,
                    new { options = "configs/examples/orb/backtest-demo.json", data = "configs/examples/orb/history-demo.csv" });
                var run = await ConsoleTestRunner.Run("experiment-run", definition);
                Assert.True(run.ExitCode == 0, run.Stderr);
                var normalized = Encoding.UTF8.GetBytes(run.Stdout.Replace("\r\n", "\n"));
                Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(normalized)));

                var row = rows[i];
                Assert.Equal(i + 1L, row.Job);
                Assert.Equal(1, row.Index);
                Assert.Equal("Synthetic", row.Stage);
                Assert.Equal("Complete", row.Status);
                var evidence = CampaignStore.ReadEvidence(directory, row.Job);
                var trace = Convert.FromBase64String(evidence["trace"]!.GetValue<string>());
                Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(trace)), row.ReportSha256);
                using var expected = JsonDocument.Parse(run.Stdout, options);
                using var actual = JsonDocument.Parse(trace, options);
                var difference = FirstDifference(expected.RootElement, actual.RootElement);
                Assert.True(difference is null, $"Essai {row.Job}, écart au chemin {difference}");
                CheckMetrics(expected.RootElement, row.Metrics!);
                CheckSeries(expected.RootElement.GetProperty("sessions"), evidence["parameters"]!["trial"]!["series"]!.AsArray());
            }
        }
        finally { temp.Delete(recursive: true); }
    }

    private static void CheckMetrics(JsonElement report, ReportMetrics metrics)
    {
        var totals = report.GetProperty("metrics");
        var days = report.GetProperty("sessions");
        Assert.True(metrics.Complete);
        Assert.Equal("ORB", metrics.Strategy);
        Assert.Equal(totals.GetProperty("tradeCount").GetInt32(), metrics.Trades);
        Assert.Equal(totals.GetProperty("sessionCount").GetInt32(), metrics.Sessions);
        Assert.Equal(totals.GetProperty("feesUsd").GetDecimal(), metrics.FeesUsd);
        Assert.Equal(totals.GetProperty("netUsd").GetDecimal(), metrics.NetUsd);
        Assert.Equal(totals.GetProperty("maxDrawdownUsd").GetDecimal(), metrics.MaxDrawdownUsd);
        Assert.Equal(days[0].GetProperty("date").GetString(), metrics.Start);
        Assert.Equal(days[days.GetArrayLength() - 1].GetProperty("date").GetString(), metrics.End);
        var triggered = days.EnumerateArray().SelectMany(d => d.GetProperty("events").EnumerateArray())
            .Any(e => e.GetProperty("kind").GetString() == "Suspended" && e.GetProperty("detail").GetString() == "DrawdownLimit");
        Assert.Equal(triggered, metrics.DrawdownTriggered);
    }

    private static void CheckSeries(JsonElement sessions, JsonArray series)
    {
        Assert.Equal(sessions.GetArrayLength(), series.Count);
        for (var i = 0; i < series.Count; i++)
        {
            var day = sessions[i];
            var point = series[i]!;
            var opening = day.GetProperty("initialUsd").GetDecimal();
            var closing = day.GetProperty("availableCashUsd").GetDecimal() + day.GetProperty("unsettledUsd").GetDecimal();
            Assert.Equal(day.GetProperty("date").GetString(), point["sessionDate"]!.GetValue<string>());
            Assert.Equal(opening, point["openingEquityUsd"]!.GetValue<decimal>());
            Assert.Equal(closing, point["closingEquityUsd"]!.GetValue<decimal>());
            Assert.Equal(day.GetProperty("trades").GetArrayLength(), point["trades"]!.GetValue<int>());
            Assert.Equal(opening + day.GetProperty("netUsd").GetDecimal(), closing);
        }
    }

    [Theory]
    [InlineData("98.97", "98.98", "$.events[0].priceUsd")]
    [InlineData("DrawdownLimit", "WeeklyLossLimit", "$.events[1].detail")]
    [InlineData("0.0000", "0.0001", "$.openRiskEur")]
    [InlineData("{\"kind\":\"Open\"},{\"kind\":\"Armed\"}", "{\"kind\":\"Armed\"},{\"kind\":\"Open\"}", "$.events[2].kind")]
    [InlineData(",{\"kind\":\"Armed\"}", "", "$.events.length")]
    [InlineData(",\"shares\":5", "", "$.events[0].shares")]
    [InlineData("\"shares\":5", "\"shares\":5,\"extra\":null", "$.events[0].extra")]
    public void ComparatorLocatesDivergencesEvenWhenFinalValueMatches(string before, string after, string path)
    {
        const string reference = """
            {
              "finalUsd":2200,
              "events":[{"kind":"Filled","priceUsd":98.97,"shares":5},{"kind":"Rejected","detail":"DrawdownLimit"},
                        {"kind":"Open"},{"kind":"Armed"}],
              "openRiskEur":0.0000
            }
            """;
        using var expected = JsonDocument.Parse(reference);
        using var actual = JsonDocument.Parse(reference.Replace(before, after));
        Assert.Equal(path, FirstDifference(expected.RootElement, actual.RootElement));
    }

    // Ne dépend ni des modèles métier ni du convertisseur de rapports. L'ordre des tableaux est significatif.
    private static string? FirstDifference(JsonElement expected, JsonElement actual, string path = "$")
    {
        if (expected.ValueKind != actual.ValueKind) return path;
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var member in expected.EnumerateObject())
                {
                    var child = $"{path}.{member.Name}";
                    if (!actual.TryGetProperty(member.Name, out var value)) return child;
                    if (FirstDifference(member.Value, value, child) is { } difference) return difference;
                }
                foreach (var member in actual.EnumerateObject())
                    if (!expected.TryGetProperty(member.Name, out _)) return $"{path}.{member.Name}";
                return null;
            case JsonValueKind.Array:
                if (expected.GetArrayLength() != actual.GetArrayLength()) return $"{path}.length";
                for (var i = 0; i < expected.GetArrayLength(); i++)
                    if (FirstDifference(expected[i], actual[i], $"{path}[{i}]") is { } mismatch) return mismatch;
                return null;
            default:
                return JsonElement.DeepEquals(expected, actual) ? null : path;
        }
    }
}
