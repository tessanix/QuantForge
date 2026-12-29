using TradingBot.Backtesting;
using TradingBot.Infrastructure;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Core;

if (args is not (["validate", _] or ["size", _, _] or ["simulate", _, _] or ["backtest", _, _, _]))
{
    Console.Error.WriteLine(
        "Usage : backtest <orb.json> <options.json> <history.csv> | validate <orb.json> | simulate <orb.json> <day.json> | size <orb.json> <scenario.json>");
    return 2;
}

try
{
    var options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    var settings = Load<OpeningRangeBreakoutSettings>(args[1]);
    switch (args[0])
    {
        case "backtest":
            var run = BacktestEngine.Run(settings, Load<BacktestOptions>(args[2]), DemoCsv.Parse(File.ReadLines(args[3])), DemoCsv.Schedule);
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
    Console.WriteLine($"Configuration ORB valide ({settings.OpeningMinutes} min, {settings.MaxCandidates} candidats maximum).");
    return 0;

    T Load<T>(string path) where T : class
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
               ?? throw new JsonException("Configuration vide.");
    }
}
catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or ArgumentException
                                  or FormatException or OverflowException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
