using System.Text.Json;
using QuantForge.Application;
using QuantForge.Infrastructure.Reporting;

namespace QuantForge.Console;
internal static class CampaignCli
{
    private static readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task<int> Run(string[] args)
    {
        if (args[0] == "campaign-detail")
        {
            if (!long.TryParse(args[2], out var job)) throw new ArgumentException("Numéro d'essai invalide.");
            var evidence = CampaignStore.ReadEvidence(args[1], job);
            if (evidence["error"] is null)
            {
                var command = evidence["command"]?.GetValue<string>() ?? throw new InvalidDataException("Commande absente.");
                var stage = evidence["stage"]?.GetValue<string>() ?? throw new InvalidDataException("Nature absente.");
                var recorded = evidence["manifest"]?["metadata"]?["stage"]?.GetValue<string>();
                WarnIfInconsistent(job, CampaignRunner.StageWarning(command, stage, recorded));
            }
            System.Console.WriteLine(evidence.ToJsonString(_json));
            return 0;
        }
        if (args[0] == "campaign-read")
        {
            foreach (var (row, stage) in CampaignStore.ReadWithExperimentStages(args[1]))
            {
                if (row.Index == 1 && row.Status != "Failed" && row.Detail is null)
                    WarnIfInconsistent(row.Job, CampaignRunner.StageWarning(row.Command, row.Stage, stage));
                if (args.Length == 2 || string.Equals(args[2], row.Metrics?.Strategy, StringComparison.OrdinalIgnoreCase))
                    System.Console.WriteLine(JsonSerializer.Serialize(row, _json));
            }
            return 0;
        }
        var summary = args[0] == "campaign-run"
            ? await CampaignRunner.RunAsync(args[1], args[2])
            : await CampaignRunner.ImportAsync(args[1], args[2], args.Length == 4 ? args[3] : "Unspecified",
                System.Console.Error.WriteLine);
        System.Console.WriteLine(JsonSerializer.Serialize(summary, _json));
        return summary.Failed + summary.Incomplete == 0 ? 0 : 1;
    }

    private static void WarnIfInconsistent(long job, string? warning)
    {
        if (warning is not null)
            System.Console.Error.WriteLine($"Avertissement pour l'essai {job} — {warning}");
    }
}
