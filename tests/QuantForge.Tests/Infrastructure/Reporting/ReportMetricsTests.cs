using System.Text.Json;
using QuantForge.Infrastructure.Reporting;
using Xunit;

namespace QuantForge.Tests;

public sealed class ReportMetricsTests
{
    private const string Ict = """
        {
            "complete":true, "calendarBasis":"Hypothetical", "expiryId":"ESH3",
            "startUtc":"2023-02-01T00:00:00Z", "endUtc":"2023-02-02T00:00:00Z", "stop":null,
            "result":{
                "complete":true, "hasOpenPosition":false, "hasPendingOrder":false, "reservedRiskUsd":0,
                "sessions":[{}], "contextCoverage":{"readyFraction":0.75}, "maxDrawdownUsd":15.125,
                "events":[
                    {"kind":"Rejected","sizing":{"roundTripFeesUsd":12}},
                    {"kind":"Filled","sizing":{"roundTripFeesUsd":2.75}},
                    {"kind":"Closed","netUsd":-9.25}
                ],
                "riskEvents":[{"reason":null},{"reason":"DrawdownLimit"}]
            }
        }
        """;

    private const string Ichimoku = """
        {
            "intrabarPolicy":"ExploratoryAdverseFirst", "expiryStatus":"Unknown", "ambiguousMinutes":3,
            "startUtc":"2023-02-01T00:00:00Z", "endUtc":"2023-02-02T00:00:00Z",
            "hasOpenPosition":false, "finalReservation":null, "trades":[{"netUsd":-1},{"netUsd":3}]
        }
        """;

    private const string Equities = """
        {
            "metrics":{"sessionCount":1,"tradeCount":1,"netUsd":8,"feesUsd":2,"maxDrawdownUsd":0},
            "sessions":[{"date":"2023-02-01","trades":[{}],"netUsd":8,"openRiskEur":0,
                "events":[{"kind":"Suspended","detail":"DrawdownLimit"}]}]
        }
        """;

    [Fact]
    public void IctReportsClosedNetWithoutSubtractingFeesAgain()
    {
        var row = Assert.Single(Read("ict-replay", Ict));
        Assert.True(row.Complete);
        Assert.Equal("ESH3", row.Instrument);
        Assert.Equal(1, row.Trades);
        Assert.Equal(-9.25m, row.NetUsd);
        Assert.Equal(2.75m, row.FeesUsd);
        Assert.Equal(15.125m, row.MaxDrawdownUsd);
        Assert.True(row.DrawdownTriggered);
        Assert.Equal(0.75m, row.ContextFraction);
        Assert.Null(Assert.Single(Read("ict-replay", Ict.Replace("\"contextCoverage\":{\"readyFraction\":0.75},", ""))).ContextFraction);
    }

    [Fact]
    public void IctPreservesCoverageDenominatorsAndChecksTheRatio()
    {
        var json = Ict.Replace("\"readyFraction\":0.75", "\"readyFraction\":0.75,\"readySlots\":3,\"scheduledSlots\":4");
        var row = Assert.Single(Read("ict-replay", json));
        Assert.Equal(3, row.ReadySlots);
        Assert.Equal(4, row.ScheduledSlots);
        Assert.Throws<InvalidDataException>(() => Read("ict-replay", json.Replace("0.75", "0.5")));
    }

    [Fact]
    public void IctUsesProcessedBoundaryForInterruptedRuns()
    {
        var prefix = Ict.Replace("\"complete\":true", "\"complete\":false").Replace("\"stop\":null",
            "\"stop\":{\"reason\":\"Lacune\",\"lastProcessedEndUtc\":\"2023-02-01T12:00:00Z\"}");
        var row = Assert.Single(Read("ict-replay", prefix));
        Assert.False(row.Complete);
        Assert.Equal("Lacune", row.StopReason);
        Assert.Equal("2023-02-01T12:00:00Z", row.End);
        Assert.Equal(1, row.Trades);
        Assert.Null(row.NetUsd);
        Assert.Null(row.FeesUsd);
    }

    [Theory]
    [InlineData("\"hasPendingOrder\":false", "\"hasPendingOrder\":true")]
    [InlineData("\"hasOpenPosition\":false", "\"hasOpenPosition\":true")]
    [InlineData("\"reservedRiskUsd\":0", "\"reservedRiskUsd\":1")]
    public void IctRejectsActiveStateEvenWhenMarkedComplete(string before, string after)
    {
        var row = Assert.Single(Read("ict-replay", Ict.Replace(before, after)));
        Assert.False(row.Complete);
        Assert.Null(row.NetUsd);
        Assert.NotNull(row.StopReason);
    }

    [Theory]
    [InlineData("ichimoku-csv-v1-provenance")]
    [InlineData("ichimoku-csv-v1-resolved")]
    [InlineData("ichimoku-csv-v1-equal-events")]
    public void IchimokuPreservesAmbiguitiesAndDoesNotInventMissingMetrics(string command)
    {
        var row = Assert.Single(Read(command, "{\"replay\":" + Ichimoku + "}"));
        Assert.True(row.Complete);
        Assert.Contains("minutes ambiguës=3", row.Variant);
        Assert.Equal(2, row.Trades);
        Assert.Equal(2m, row.NetUsd);
        Assert.Null(row.DrawdownTriggered);
        Assert.Null(row.Sessions);
        Assert.Null(row.MaxDrawdownUsd);
        Assert.Null(row.FeesUsd);
    }

    [Theory]
    [InlineData("\"traceStoppedAtUtc\":\"2023-02-01T01:00:00Z\",\"finalReservation\":null")]
    [InlineData("\"finalReservation\":{}")]
    public void IchimokuDistinguishesTracesAndPendingOrdersFromCompletedRuns(string state)
    {
        var row = Assert.Single(Read("ichimoku-replay", Ichimoku.Replace("\"finalReservation\":null", state)));
        Assert.False(row.Complete);
        Assert.NotNull(row.StopReason);
        Assert.Null(row.NetUsd);
    }

    [Fact]
    public void SimulationDoesNotAssumeDrawdownMonitoring()
    {
        var row = Assert.Single(Read("simulate", """
            {"date":"2023-02-01","trades":[{"feesUsd":0.5}],"openRiskEur":0,"netUsd":12}
            """));
        Assert.Equal(12m, row.NetUsd);
        Assert.Equal(0.5m, row.FeesUsd);
        Assert.Equal(row.Start, row.End);
        Assert.Null(row.DrawdownTriggered);
    }

    [Fact]
    public void ComparisonKeepsWitnessAndPlanWindow()
    {
        var rows = Read("compare-2023", $$"""
            [
                {"plan":null,"report":{{Equities}}},
                {"plan":{"strategy":"TrendPullback","variant":1,"entryStart":"09:40","entryEnd":"11:45"},
                 "report":{{Equities}}}
            ]
            """);
        Assert.Equal(2, rows.Count);
        Assert.Equal("ORB", rows[0].Strategy);
        Assert.True(rows[0].DrawdownTriggered);
        Assert.Equal("TrendPullback", rows[1].Strategy);
        Assert.Equal("V1 09:40-11:45", rows[1].Variant);
        Assert.Equal(8m, rows[1].NetUsd);
    }

    [Fact]
    public void StudyDistinguishesIdenticallyNamedScenariosByExecutionParameters()
    {
        const string scenario = """
            {
                "scenario":{"name":"Time60","group":"Sorties","strategy":{},"options":{"slippageBps":0}},
                "metrics":{"sessionCount":1,"tradeCount":1,"netUsd":-3,"feesUsd":1,"maxDrawdownUsd":3},
                "days":[{"date":"2023-02-01","netUsd":-3,"trades":1}],"drawdownLock":null
            }
            """;
        var rows = Read("study-2023", "[" + scenario + "," + scenario.Replace("Bps\":0", "Bps\":1") + "]");
        Assert.Equal(2, rows.Count);
        Assert.NotEqual(rows[0].Variant, rows[1].Variant);
        Assert.Contains("slippageBps=1", rows[1].Variant);
        Assert.Equal(1, rows[1].Scenario!.Value.GetProperty("options").GetProperty("slippageBps").GetInt32());
        Assert.False(rows[1].DrawdownTriggered);
    }

    [Fact]
    public void InvalidReportsCannotBecomeSuccessfulZeroTradeRuns()
    {
        Assert.Throws<InvalidDataException>(() => Read("compare-2023", "[]"));
        Assert.Throws<InvalidDataException>(() => Read("backtest", Equities.Replace("tradeCount\":1", "tradeCount\":2")));
        Assert.Throws<InvalidDataException>(() => Read("ict-replay", Ict.Replace("0.75", "1.01")));
        Assert.Throws<InvalidDataException>(() => Read("simulate", "{}"));
        Assert.Throws<InvalidDataException>(() => Read("validate", "{}"));
    }

    private static IReadOnlyList<ReportMetrics> Read(string command, string json)
    {
        using var document = JsonDocument.Parse(json);
        return ReportMetrics.Read(command, document.RootElement);
    }
}
