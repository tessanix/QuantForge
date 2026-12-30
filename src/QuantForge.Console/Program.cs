using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure;
using QuantForge.Infrastructure.MarketData;

if (args is not (["validate", _] or ["size", _, _] or ["simulate", _, _] or ["backtest", _, _, _] or ["compare-2023", _, _, _, _, _] or ["study-2023", _, _, _, _] or ["replay-2023", _, _, _, _] or ["replay-march-2023", _, _, _, _] or ["fetch-bars", _, _, _]))
{
    Console.Error.WriteLine(
        "Usage : compare-2023 <orb.json> <options.json> <universe.json> <directory> <strategies.json> | study-2023 ou replay-2023 <orb.json> <options.json> <universe.json> <directory> | replay-march-2023 <orb.json> <options.json> <symbol> <bars.json> | fetch-bars <symbol> <start-utc> <end-exclusive-utc> | backtest <orb.json> <options.json> <history.csv> | validate <orb.json> | simulate <orb.json> <day.json> | size <orb.json> <scenario.json>");
    return 2;
}

try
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

    var settings = Load<OpeningRangeBreakoutSettings>(args[1]);
    switch (args[0])
    {
        case "compare-2023":
            var comparison = HistoricalReplay.Compare2023(
                settings,
                Load<BacktestOptions>(args[2]),
                Load<HistoricalUniverse>(args[3]),
                Load<IntradayPlan[]>(args[5]),
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            Console.WriteLine(JsonSerializer.Serialize(comparison, options));
            return 0;

        case "study-2023":
            var study = AnnualStudy.Run(
                settings,
                Load<BacktestOptions>(args[2]),
                Load<HistoricalUniverse>(args[3]),
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            Console.WriteLine(JsonSerializer.Serialize(study, options));
            return 0;

        case "replay-2023":
            var universe = Load<HistoricalUniverse>(args[3]);
            var annual = HistoricalReplay.Run2023(
                settings,
                Load<BacktestOptions>(args[2]),
                universe,
                (ticker, month) => AlpacaMonthlyCache.Read(args[4], ticker, month)
            );
            Console.WriteLine(JsonSerializer.Serialize(new { universe, annual.Strategy, annual.Options,
                annual.WarmupDays, annual.FinalUsd, annual.Metrics, annual.Sessions }, options));
            return 0;

        case "replay-march-2023":
            var symbol = args[3].ToUpperInvariant();
            if (symbol.Length == 0 || !symbol.All(char.IsAsciiLetter))
                throw new ArgumentException("Symbole invalide.");
            var minutes = Load<AlpacaBar[]>(args[4]).Select(bar =>
            {
                if (bar is null) throw new InvalidDataException("Bougie absente.");
                var end = bar.StartUtc.AddMinutes(1);
                return new HistoricalMinuteBar(symbol, bar.StartUtc, end, end,
                    bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
            });
            var replay = HistoricalReplay.Run(settings, Load<BacktestOptions>(args[2]), symbol, minutes);
            Console.WriteLine(JsonSerializer.Serialize(replay, options));
            return 0;

        case "backtest":
            var run = BacktestEngine.Run(
                settings,
                Load<BacktestOptions>(args[2]),
                DemoCsv.Parse(File.ReadLines(args[3])),
                DemoCsv.Schedule
            );
            Console.WriteLine(JsonSerializer.Serialize(run, options));
            return 0;

        case "simulate":
            var report = SyntheticSession.Run(settings, Load<SyntheticDay>(args[2]));
            Console.WriteLine(JsonSerializer.Serialize(report, options));
            return 0;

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
catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or ArgumentException
                                  or FormatException or OverflowException or HttpRequestException or InvalidDataException or TaskCanceledException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
