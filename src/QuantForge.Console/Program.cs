using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Application;
using QuantForge.Console;
using QuantForge.Core;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure.MarketData;

static bool IsValidCommand(string[] args) => args is
            ["compare-es-data", _, _, _, _, _]
            or ["verify-es-provenance", _, _, _, _, _, _]
            or ["validate", _]
            or ["size", _, _]
            or ["fetch-bars", _, _, _];

try
{
    if (args is ["normalize-market-data" or "validate-market-data" or "analyze-market-coverage", var first, var second, var third])
    {
        if (args.Skip(1).Any(value => value.StartsWith("--", StringComparison.Ordinal)))
            throw new ArgumentException("Chemins attendus.");
        object report = args[0] switch
        {
            "normalize-market-data" => DatabentoBatch.Normalize(first, second, third),
            "validate-market-data" => DatabentoBatch.Validate(first, second, third),
            _ => MarketCoverage.Analyze(first, second, third)
        };
        Console.WriteLine(JsonSerializer.Serialize(report, JsonSerializerOptions.Web));
        return 0;
    }
    if (args is ["campaign-replay", _, _, _])
        return await Explore(args);
    if (args is ["explore", _, "--count"])
    {
        Console.WriteLine(JsonSerializer.Serialize(ExplorationRunner.Count(args[1]), JsonSerializerOptions.Web));
        return 0;
    }
    // Une option mal placée ne doit jamais devenir un chemin de publication.
    if (args is ["explore", _, var destination, ..] && !destination.StartsWith("--", StringComparison.Ordinal))
        return await Explore(args);
    if (args is ["campaign-run" or "campaign-import", _, _] or ["campaign-import", _, _, _]
        or ["campaign-read", _] or ["campaign-read" or "campaign-detail", _, _])
    {
        return await CampaignCli.Run(args);
    }
    if (args is ["experiment-run", _] or ["experiment-run", _, "--manifest", _])
    {
        var output = ExperimentRunner.RunDefinition(args[1], args.Length == 4 ? args[3] : null);
        using var stream = Console.OpenStandardOutput();
        stream.Write(output.Bytes);
        return output.Complete ? 0 : 1;
    }
    if (IsValidCommand(args)) return await Execute(args);
    Console.Error.WriteLine("Expérience : experiment-run <définition.json> [--manifest <nouveau.json>]");
    Console.Error.WriteLine("Campagnes : campaign-run <plan.jsonl> <nouveau-dossier> | campaign-import <dossier-source> <nouveau-dossier> [Historical|Synthetic|Unspecified] | campaign-read <campagne> [stratégie]");
    Console.Error.WriteLine("Justificatifs : campaign-detail <campagne> <numéro d'essai>");
    Console.Error.WriteLine("Rejeu contrôlé : campaign-replay <campagne> <numéro d'essai> <nouveau-dossier>");
    Console.Error.WriteLine("Niveau facultatif pour les grilles : --detail Summary|Trades|Full");
    Console.Error.WriteLine("Exécution : --workers N --memory-mib N --buffer-mib N --progress --checkpoint <dossier> --pause-after N");
    Console.Error.WriteLine("Exploration : explore <plan.json> --count | explore <plan.json> <nouveau-dossier> [options]");
    Console.Error.WriteLine("Usage : validate <orb.json> | size <orb.json> <scenario.json> | fetch-bars <symbol> <start-utc> <end-exclusive-utc>");
    Console.Error.WriteLine("normalize-market-data | validate-market-data <requêtes.json> <brut> <lot>");
    Console.Error.WriteLine("analyze-market-coverage <lot> <statuts> <calendrier.json>");
    Console.Error.WriteLine("Données ES : compare-es-data <local.csv> <databento.csv> <symbole> <début UTC> <fin UTC exclusive>");
    Console.Error.WriteLine("Provenance ES : verify-es-provenance <bougies.csv> <séances.json> <échéances.json> <manifeste-status.json> <répertoire-normalisé> <répertoire-brut>");
    return 2;
}

catch (ExplorationPaused pause)
{
    Console.Error.WriteLine(pause.Message);
    return 3;
}
catch (OperationCanceledException) when (args is ["campaign-replay" or "explore", ..])
{
    Console.Error.WriteLine("Exploration annulée. Les lots déjà publiés restent disponibles.");
    return 3;
}
catch (Exception error) when (CampaignRunner.IsExperimentError(error))
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static async Task<int> Explore(string[] args)
{
    using var cancellation = new CancellationTokenSource();
    void Cancel(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        cancellation.Cancel();
    }

    Console.CancelKeyPress += Cancel;
    try
    {
        WorkerOptions Options() => WorkerArguments.Parse(args[3..]) with
        {
            Cancellation = cancellation.Token,
            ReportProgress = Console.Error.WriteLine
        };
        var result = args[0] == "campaign-replay"
            ? await ExplorationRunner.ReplayAsync(args[1], args[2], args[3], cancellation.Token)
            : await ExplorationRunner.RunAsync(args[1], args[2], Options());
        Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true
        }));
        return result.Summary.Failed + result.Summary.Incomplete == 0 ? 0 : 1;
    }
    finally { Console.CancelKeyPress -= Cancel; }
}

static async Task<int> Execute(string[] args)
{
    var options = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    if (args[0] == "fetch-bars")
    {
        var key = Environment.GetEnvironmentVariable("ALPACA_API_KEY");
        var secret = Environment.GetEnvironmentVariable("ALPACA_API_SECRET");
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Définir ALPACA_API_KEY et ALPACA_API_SECRET dans l’environnement.");
        string[] formats = ["O", "yyyy-MM-ddTHH:mm:ssK"];
        if (!System.Text.RegularExpressions.Regex.IsMatch(args[2], @"(Z|[+-]\d{2}:\d{2})$") ||
            !System.Text.RegularExpressions.Regex.IsMatch(args[3], @"(Z|[+-]\d{2}:\d{2})$") ||
            !DateTimeOffset.TryParseExact(args[2], formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var start) ||
            !DateTimeOffset.TryParseExact(args[3], formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var end))
            throw new ArgumentException("Horodatages ISO attendus avec décalage explicite.");
        using var http = new HttpClient { BaseAddress = new Uri("https://data.alpaca.markets/") };
        http.DefaultRequestHeaders.Add("APCA-API-KEY-ID", key);
        http.DefaultRequestHeaders.Add("APCA-API-SECRET-KEY", secret);
        var bars = await new AlpacaHistoricalBarsClient(http).GetMinuteBarsAsync(args[1], start, end);
        Console.WriteLine(AlpacaBarJson.Format(bars));
        return 0;
    }

    if (args[0] == "compare-es-data")
    {
        static DateTimeOffset ParseUtc(string value)
        {
            if (!value.EndsWith("Z", StringComparison.Ordinal) ||
                !DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var time) || time.Offset != TimeSpan.Zero)
                throw new ArgumentException("Horodatage UTC avec Z attendu.");
            return time;
        }

        var local = EsMinuteCsv.Parse(File.ReadLines(args[1]), TimeZoneInfo.Utc, timestampIsEnd: false);
        var vendor = EsVendorComparison.ParseDatabento(File.ReadLines(args[2]), args[3], pricesInPoints: true);
        var comparison = EsVendorComparison.Compare(local, vendor, ParseUtc(args[4]), ParseUtc(args[5]));
        Console.WriteLine(JsonSerializer.Serialize(comparison, options));
        return 0;
    }
    if (args[0] == "verify-es-provenance")
    {
        var provenance = EsProvenanceVerifier.Verify(args[1], args[2], args[3], args[4], args[5], args[6]);
        Console.WriteLine(JsonSerializer.Serialize(new { provenance.ReplaySha256, provenance.Partitions, CandleCount = provenance.Candles.Count }, options));
        return 0;
    }
    var settings = Load<OpeningRangeBreakoutSettings>(args[1]);
    switch (args[0])
    {
        case "size":
            var result = PositionSizer.Calculate(settings, Load<SizingInput>(args[2]));
            Console.WriteLine(JsonSerializer.Serialize(result, options));
            return 0;
    }

    settings.Validate();
    Console.WriteLine(
        $"Configuration ORB valide ({settings.OpeningMinutes} min, {settings.MaxCandidates} candidats maximum).");
    return 0;

    T Load<T>(string path) where T : class
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
               ?? throw new JsonException("Configuration vide.");
    }
}
