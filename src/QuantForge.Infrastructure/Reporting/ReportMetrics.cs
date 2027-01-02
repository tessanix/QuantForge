using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuantForge.Infrastructure.Reporting;

/// <summary>
/// Une ligne par variante simulée. Montants en USD, couverture entre zéro et un.
/// Le net est déjà diminué des frais. Un verrou déclenché décrit un événement observé,
/// sans indiquer si le contrôle était activé dans la configuration.
/// </summary>
public sealed record ReportMetrics(
    string Strategy,
    string Variant,
    string? Instrument,
    string? Start,
    string? End,
    int? Sessions,
    int Trades,
    decimal? NetUsd,
    decimal? FeesUsd,
    decimal? MaxDrawdownUsd,
    decimal? ContextFraction,
    bool? DrawdownTriggered,
    bool Complete,
    string? StopReason
) {
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ReadySlots { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ScheduledSlots { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Scenario { get; init; }

    public static IReadOnlyList<ReportMetrics> Read(string command, JsonElement report)
    {
        try
        {
            return command switch
            {
                "simulate" => [ReadSimulation(report)],
                "backtest" or "replay-2023" or "replay-march-2023" => [ReadEquities(report, "ORB", command)],
                "study-2023" => ReadStudy(report),
                "compare-2023" => ReadComparison(report),
                "ict-replay" => [ReadIct(report)],
                "ichimoku-csv-v1-provenance" or "ichimoku-csv-v1-resolved" or "ichimoku-csv-v1-equal-events"
                    => [ReadIchimoku(report.GetProperty("replay"))],
                "ichimoku-replay" or "ichimoku-csv-observed" or "ichimoku-csv-unknown" or "ichimoku-csv"
                    or "ichimoku-csv-v1" or "ichimoku-csv-v1-diagnostic" => [ReadIchimoku(report)],
                _ => throw new InvalidDataException($"Commande de simulation inconnue ({command}).")
            };
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException
            or FormatException or OverflowException)
        {
            throw new InvalidDataException($"Rapport {command} incomplet ou mal formé.", error);
        }
    }

    private static ReportMetrics ReadSimulation(JsonElement report)
    {
        var date = Text(report, "date");
        var trades = report.GetProperty("trades");
        var fees = trades.EnumerateArray().Sum(t => t.GetProperty("feesUsd").GetDecimal());
        var net = report.GetProperty("netUsd").GetDecimal();
        var flat = report.GetProperty("openRiskEur").GetDecimal() == 0;
        return new("ORB", "simulate", null, date, date, 1, trades.GetArrayLength(),
            flat ? net : null, fees, null, null, null, flat, flat ? null : "Risque ouvert.");
    }

    private static ReportMetrics[] ReadComparison(JsonElement report)
    {
        if (report.GetArrayLength() == 0) throw new InvalidDataException("Comparaison vide.");
        return report.EnumerateArray().Select(row =>
        {
            var plan = row.GetProperty("plan");
            var run = row.GetProperty("report");
            if (plan.ValueKind == JsonValueKind.Null) return ReadEquities(run, "ORB", "Témoin");
            var variant = plan.GetProperty("variant").GetInt32();
            var window = $"{Text(plan, "entryStart")}-{Text(plan, "entryEnd")}";
            return ReadEquities(run, Text(plan, "strategy"), $"V{variant} {window}") with { Scenario = plan.Clone() };
        }).ToArray();
    }

    private static ReportMetrics[] ReadStudy(JsonElement report)
    {
        if (report.GetArrayLength() == 0) throw new InvalidDataException("Étude vide.");
        // AnnualEquityStudy émet la référence en premier. Plusieurs sorties ont un nom identique
        // et ne se distinguent que par le glissement ou la règle d'exécution du stop.
        var baseline = report[0].GetProperty("scenario");
        return report.EnumerateArray().Select(row =>
        {
            var scenario = row.GetProperty("scenario");
            var variant = $"{Text(scenario, "group")} / {Text(scenario, "name")}";
            foreach (var section in new[] { "strategy", "options" })
            {
                var reference = baseline.GetProperty(section);
                foreach (var setting in scenario.GetProperty(section).EnumerateObject())
                    if (!JsonElement.DeepEquals(reference.GetProperty(setting.Name), setting.Value))
                        variant += $" {setting.Name}={setting.Value}";
            }
            return ReadEquities(row, "ORB", variant, study: true) with { Scenario = scenario.Clone() };
        }).ToArray();
    }

    private static ReportMetrics ReadEquities(
        JsonElement report,
        string strategy,
        string variant,
        bool study = false
    ) {
        var metrics = report.GetProperty("metrics");
        var days = report.GetProperty(study ? "days" : "sessions");
        var sessions = days.GetArrayLength();
        var trades = days.EnumerateArray().Sum(day => study
            ? day.GetProperty("trades").GetInt32() : day.GetProperty("trades").GetArrayLength());
        var net = days.EnumerateArray().Sum(day => day.GetProperty("netUsd").GetDecimal());
        if (sessions != metrics.GetProperty("sessionCount").GetInt32() ||
            trades != metrics.GetProperty("tradeCount").GetInt32() || net != metrics.GetProperty("netUsd").GetDecimal())
            throw new InvalidDataException("Mesures incompatibles avec les séances du rapport.");

        var triggered = study ? report.GetProperty("drawdownLock").ValueKind != JsonValueKind.Null :
            days.EnumerateArray().Any(day => day.GetProperty("events").EnumerateArray().Any(e =>
                Text(e, "kind") == "Suspended" && e.GetProperty("detail").GetString() == "DrawdownLimit"));
        var reason = sessions == 0 ? "Aucune séance simulée." :
            !study && days.EnumerateArray().Any(day => day.GetProperty("openRiskEur").GetDecimal() != 0)
                ? "Risque ouvert." : null;
        return new(strategy, variant, null, sessions > 0 ? Text(days[0], "date") : null,
            sessions > 0 ? Text(days[sessions - 1], "date") : null, sessions, trades, reason is null ? net : null,
            metrics.GetProperty("feesUsd").GetDecimal(), metrics.GetProperty("maxDrawdownUsd").GetDecimal(),
            null, triggered, reason is null, reason);
    }

    private static ReportMetrics ReadIct(JsonElement report)
    {
        var result = report.GetProperty("result");
        var stop = report.GetProperty("stop");
        var sessions = result.GetProperty("sessions").GetArrayLength();
        var complete = report.GetProperty("complete").GetBoolean() && result.GetProperty("complete").GetBoolean();
        var active = result.GetProperty("hasPendingOrder").GetBoolean() ||
            result.GetProperty("hasOpenPosition").GetBoolean() || result.GetProperty("reservedRiskUsd").GetDecimal() != 0;
        var reason = stop.ValueKind != JsonValueKind.Null ? Text(stop, "reason") :
            active ? "Engagement ICT actif." : !complete || sessions == 0 ? "Rejeu ICT incomplet." : null;
        var end = stop.ValueKind != JsonValueKind.Null ? stop.GetProperty("lastProcessedEndUtc").GetString() :
            reason is null ? Text(report, "endUtc") : null;

        decimal net = 0, fees = 0;
        int trades = 0, fills = 0;
        foreach (var item in result.GetProperty("events").EnumerateArray())
        {
            switch (Text(item, "kind"))
            {
                case "Filled":
                    fills++;
                    fees += item.GetProperty("sizing").GetProperty("roundTripFeesUsd").GetDecimal();
                    break;
                case "Closed":
                    trades++;
                    net += item.GetProperty("netUsd").GetDecimal();
                    break;
            }
        }
        if (reason is null && fills != trades)
            throw new InvalidDataException("Entrées et sorties ICT non rapprochées.");
        decimal? fraction = null;
        int? ready = null, scheduled = null;
        if (result.TryGetProperty("contextCoverage", out var coverage))
        {
            if (coverage.GetProperty("readyFraction") is { ValueKind: not JsonValueKind.Null } value)
                fraction = value.GetDecimal();
            if (coverage.TryGetProperty("readySlots", out _) || coverage.TryGetProperty("scheduledSlots", out _))
            {
                ready = coverage.GetProperty("readySlots").GetInt32();
                scheduled = coverage.GetProperty("scheduledSlots").GetInt32();
                decimal? expected = scheduled == 0 ? null : (decimal)ready.Value / scheduled.Value;
                if (ready < 0 || ready > scheduled || expected != fraction)
                    throw new InvalidDataException("Décompte des créneaux ICT incohérent.");
            }
        }
        if (fraction is < 0 or > 1) throw new InvalidDataException("Couverture ICT hors limites.");
        return new("ICT", Text(report, "calendarBasis"), Text(report, "expiryId"), Text(report, "startUtc"),
            end, sessions, trades, reason is null ? net : null, reason is null ? fees : null,
            result.GetProperty("maxDrawdownUsd").GetDecimal(), fraction, HasDrawdown(result), reason is null, reason)
            { ReadySlots = ready, ScheduledSlots = scheduled };
    }

    private static ReportMetrics ReadIchimoku(JsonElement report)
    {
        var start = report.GetProperty("startUtc").GetString();
        var end = report.GetProperty("endUtc").GetString();
        var active = report.GetProperty("hasOpenPosition").GetBoolean() ||
            report.GetProperty("finalReservation").ValueKind != JsonValueKind.Null;
        var reason = report.TryGetProperty("traceStoppedAtUtc", out var trace) && trace.ValueKind != JsonValueKind.Null
            ? "Trace diagnostique interrompue." : active ? "Engagement Ichimoku actif." :
            start is null || end is null ? "Période Ichimoku absente." : null;
        var trades = report.GetProperty("trades");
        var net = trades.EnumerateArray().Sum(trade => trade.GetProperty("netUsd").GetDecimal());
        var variant = $"{Text(report, "intrabarPolicy")} / {Text(report, "expiryStatus")}";
        var ambiguous = report.GetProperty("ambiguousMinutes").GetInt32();
        if (ambiguous > 0) variant += $" / minutes ambiguës={ambiguous}";
        // Les anciens rapports et les rejeux sans suivi du risque n'indiquent pas les séances.
        var sessions = report.TryGetProperty("riskSessions", out var riskSessions) ? riskSessions.GetArrayLength() : 0;
        return new("Ichimoku", variant, null, start, end, sessions == 0 ? null : sessions, trades.GetArrayLength(),
            reason is null ? net : null, null, null, null, sessions == 0 ? null : HasDrawdown(report), reason is null, reason);
    }

    private static bool HasDrawdown(JsonElement result) =>
        result.GetProperty("riskEvents").EnumerateArray().Any(e => e.GetProperty("reason").GetString() == "DrawdownLimit");

    private static string Text(JsonElement source, string name) =>
        source.GetProperty(name).GetString() is { Length: > 0 } value
            ? value : throw new InvalidDataException($"Champ absent ou vide ({name}).");
}
