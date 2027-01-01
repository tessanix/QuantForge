using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Market;
using QuantForge.Infrastructure.MarketData;

var output = args.Length switch
{
    0 => "results/hours-2023.json",
    1 when args[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase) => args[0],
    _ => throw new ArgumentException("Indiquer au plus un fichier JSON de destination.")
};
if (Path.Exists(output)) throw new IOException($"Destination déjà occupée : {output}");

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
};
var universe = JsonSerializer.Deserialize<HistoricalUniverse>(File.ReadAllText("configs/orb/study2023/universe-2023.json"), json)
    ?? throw new InvalidDataException("Univers absent.");
if (universe.FirstMonth != 1 || universe.LastMonth != 12 || universe.Symbols is not { Length: > 0 } ||
    universe.Symbols.Distinct().Count() != universe.Symbols.Length)
    throw new InvalidDataException("Année complète et symboles uniques requis.");

var windows = new List<HalfHour>();
var premarket = new List<Premarket>();
foreach (var symbol in universe.Symbols)
{
    decimal? previousClose = null;
    for (var month = 1; month <= 12; month++)
    {
        var days = AlpacaMonthlyCache.Read("data/raw/alpaca/sip/2023", symbol, month)
            .ToLookup(b => DateOnly.FromDateTime(b.Start.UtcDateTime));
        foreach (var date in UsEquities2023.Sessions(month))
        {
            var close = UsEquities2023.Schedule(date).CloseNewYork;
            var clock = new SessionClock(date, close);
            var bars = days[date].OrderBy(b => b.Start).ToArray();
            if (close.Hour == 16)
            {
                for (var slot = -3; slot <= 14; slot++)
                {
                    var window = HalfHour.Measure(symbol, clock.OpenUtc.AddMinutes(30 * slot), bars);
                    if (slot is >= 0 and < 13 && window.Minutes != 30)
                        throw new InvalidDataException($"Séance incomplète {date} {symbol}.");
                    windows.Add(window);
                    if (slot == -1)
                        premarket.Add(new Premarket(symbol, date, window, previousClose));
                }
            }

            // Even short sessions supply the next session's reference price.
            previousClose = bars.Single(b => b.End == clock.CloseUtc && b.AvailableAt <= b.End).Close;
        }
    }
}

var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
var periods = windows.GroupBy(w => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(w.Start, zone).DateTime))
    .OrderBy(g => g.Key)
    .Select(g => new
    {
        startNewYork = g.Key,
        samples = g.Count(),
        complete = g.Count(w => w.Minutes == 30),
        coverage = decimal.Round(g.Average(w => (decimal)w.Minutes) / 30, 5),
        medianFirstMinuteSharePct = Median(g.Where(w => w.Volume > 0)
            .Select(w => 100m * w.FirstMinuteVolume / w.Volume)),
        medianObservedVolume = Median(g.Select(w => w.Volume)),
        medianObservedRangeBps = Median(g.Where(w => w.Open > 0)
            .Select(w => (w.High!.Value - w.Low!.Value) * 10000 / w.Open!.Value))
    }).ToArray();

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
var pending = $"{output}.partial-{Guid.NewGuid():N}";
var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None);
try
{
    using (stream)
        JsonSerializer.Serialize(stream, new { universe, periods, premarket }, json);
    File.Move(pending, output);
}
finally
{
    if (File.Exists(pending)) File.Delete(pending);
}
Console.WriteLine(JsonSerializer.Serialize(periods, json));

static decimal? Median(IEnumerable<decimal> observations)
{
    var values = observations.Order().ToArray();
    if (values.Length == 0) return null;
    return decimal.Round((values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2, 2);
}

public sealed record Premarket(
    string Symbol,
    DateOnly Date,
    HalfHour Window,
    decimal? PreviousClose
) {
    public decimal? ChangeBps => PreviousClose > 0 && Window.FinalClose.HasValue
        ? decimal.Round((Window.FinalClose.Value / PreviousClose.Value - 1) * 10000, 2) : null;
}

public sealed record HalfHour(
    DateTimeOffset Start,
    int Minutes,
    decimal Volume,
    long FirstMinuteVolume,
    decimal? Open,
    decimal? High,
    decimal? Low,
    decimal? FinalClose
) {
    public static HalfHour Measure(string symbol, DateTimeOffset start, IEnumerable<HistoricalMinuteBar> bars)
    {
        var end = start.AddMinutes(30);
        var observed = bars.Where(b => b.Start >= start && b.Start < end && b.AvailableAt <= end)
            .OrderBy(b => b.Start).ToArray();
        var issues = HistoricalMinuteBarValidator.Validate(symbol, start, end, observed, end);
        if (issues.Any(i => i.Code != "MissingMinute"))
            throw new InvalidDataException($"Bougie invalide {symbol} {start:O}.");
        return new HalfHour(start, observed.Length, observed.Sum(b => b.Volume),
            observed.FirstOrDefault(b => b.Start == start)?.Volume ?? 0,
            observed.FirstOrDefault()?.Open, observed.Max(b => (decimal?)b.High), observed.Min(b => (decimal?)b.Low),
            observed.LastOrDefault(b => b.End == end)?.Close);
    }
}
