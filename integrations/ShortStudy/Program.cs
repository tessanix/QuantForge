using System.Text.Json;
using QuantForge.Backtesting;
using QuantForge.Core;
using QuantForge.Core.Indicators;
using QuantForge.Core.Market;
using QuantForge.Core.Strategies;
using QuantForge.Infrastructure.MarketData;

var output = args.Length switch
{
    0 => "results/short-2023.json",
    1 when args[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase) => args[0],
    _ => throw new ArgumentException("Indiquer au plus un fichier JSON de destination.")
};
if (Path.Exists(output)) throw new IOException($"Destination déjà occupée : {output}");

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    AllowDuplicateProperties = false
};
T Load<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(file), json)
    ?? throw new InvalidDataException(file);

var settings = Load<OpeningRangeBreakoutSettings>("configs/orb/strategyProfiles/orb-v1.json");
settings.Validate();
var universe = Load<HistoricalUniverse>("configs/orb/study2023/universe-2023.json");
if (settings.OpeningMinutes != 5 || universe.FirstMonth != 1 || universe.LastMonth != 12 ||
    universe.Symbols.Length == 0 || universe.Symbols.Distinct().Count() != universe.Symbols.Length)
    throw new InvalidDataException("Année complète, symboles uniques et plage ORB de cinq minutes requis.");

var days = new SortedDictionary<DateOnly, List<Candidate>>();
foreach (var symbol in universe.Symbols)
{
    var history = new DailyMarketHistory(settings.LookbackSessions);
    var instrument = new Instrument(symbol, "XNAS", "USD", 0.01m);
    foreach (var month in Enumerable.Range(1, 12))
    {
        var bars = AlpacaMonthlyCache.Read("data/raw/alpaca/sip/2023", symbol, month)
            .ToLookup(bar => DateOnly.FromDateTime(bar.Start.UtcDateTime));
        foreach (var date in UsEquities2023.Sessions(month))
        {
            var clock = new SessionClock(date, UsEquities2023.Schedule(date).CloseNewYork);
            var session = bars[date].Where(b => b.Start >= clock.OpenUtc && b.Start < clock.CloseUtc)
                .OrderBy(b => b.Start).ToArray();
            if (HistoricalMinuteBarValidator.Validate(symbol, clock.OpenUtc, clock.CloseUtc, session).Count > 0)
                throw new InvalidDataException($"Séance invalide {symbol} {date}");
            var range = session[..5];
            var volume = range.Sum(b => b.Volume);
            if (history.IsReady)
            {
                if (!days.TryGetValue(date, out var candidates))
                    days.Add(date, candidates = []);
                var candle = new Candle(instrument, clock.OpenUtc, range[^1].End, range.Max(b => b.AvailableAt),
                    range[0].Open, range.Max(b => b.High), range.Min(b => b.Low), range[^1].Close, volume);
                var stats = new OpeningStatistics(history.MeanOpeningVolume, history.MeanDailyVolume, history.AtrUsd);
                var candidate = Candidate.Select(settings, candle, stats, session);
                if (candidate != null) candidates.Add(candidate);
            }

            history.Add(date, session.Max(b => b.High), session.Min(b => b.Low), session[^1].Close,
                session.Sum(b => b.Volume), volume);
        }
    }
}

var limit = settings.MaxCandidates;
var sessions = days.Select(day => new
{
    Date = day.Key,
    LongOnly = Candidate.Rank(day.Value.Where(c => !c.IsShort), limit),
    ShortOnly = Candidate.Rank(day.Value.Where(c => c.IsShort), limit),
    Shared = Candidate.Rank(day.Value, limit)
}).ToArray();

var summary = new
{
    Sessions = sessions.Length,
    LongArmed = sessions.Sum(d => d.LongOnly.Length),
    ShortArmed = sessions.Sum(d => d.ShortOnly.Length),
    LongSignals = sessions.Sum(d => d.LongOnly.Count(c => c.Hit)),
    ShortSignals = sessions.Sum(d => d.ShortOnly.Count(c => c.Hit)),
    LongDays = sessions.Count(d => d.LongOnly.Any(c => c.Hit)),
    ShortDays = sessions.Count(d => d.ShortOnly.Any(c => c.Hit)),
    BothDays = sessions.Count(d => d.LongOnly.Any(c => c.Hit) && d.ShortOnly.Any(c => c.Hit)),
    SharedLongSignals = sessions.Sum(d => d.Shared.Count(c => c.Hit && !c.IsShort)),
    SharedShortSignals = sessions.Sum(d => d.Shared.Count(c => c.Hit && c.IsShort)),
    SharedDays = sessions.Count(d => d.Shared.Any(c => c.Hit)),
    SharedBothDays = sessions.Count(d => d.Shared.Any(c => c.Hit && !c.IsShort) && d.Shared.Any(c => c.Hit && c.IsShort)),
    SharedNewDays = sessions.Count(d => d.Shared.Any(c => c.Hit) && !d.LongOnly.Any(c => c.Hit)),
    SharedLostDays = sessions.Count(d => !d.Shared.Any(c => c.Hit) && d.LongOnly.Any(c => c.Hit))
};
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
var pending = $"{output}.partial-{Guid.NewGuid():N}";
var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None);
try
{
    using (stream)
        JsonSerializer.Serialize(stream, new { settings, universe, summary, sessions }, json);
    File.Move(pending, output);
}
finally
{
    if (File.Exists(pending)) File.Delete(pending);
}
Console.WriteLine(JsonSerializer.Serialize(summary, json));

public sealed record Candidate(
    string Symbol,
    bool IsShort,
    decimal RelativeVolume,
    decimal TriggerUsd,
    DateTimeOffset? FirstHitUtc
) {
    public bool Hit => FirstHitUtc.HasValue;

    public static Candidate[] Rank(IEnumerable<Candidate> source, int limit) =>
        source.OrderByDescending(c => c.RelativeVolume).ThenBy(c => c.Symbol, StringComparer.Ordinal).Take(limit).ToArray();

    public static Candidate? Select(
        OpeningRangeBreakoutSettings settings,
        Candle opening,
        OpeningStatistics history,
        IEnumerable<HistoricalMinuteBar> bars
    ) {
        var now = opening.CloseTimeUtc;
        var decision = new OpeningRangeBreakoutStrategy().EvaluateDecision(settings, opening, history, now);
        var isShort = opening.Close < opening.Open && decision.Reasons is ["NonBullishOpening"];
        if (!isShort && decision.Signal is null) return null;
        var trigger = isShort ? opening.Low - settings.TriggerTicks * opening.Instrument.TickSize : decision.Signal!.TriggerUsd;
        var first = bars.FirstOrDefault(b => b.Start >= now.AddMinutes(1) && b.Start < now.AddMinutes(55) &&
            (isShort ? b.Open <= trigger : b.Open >= trigger));
        return new Candidate(opening.Instrument.Symbol, isShort, decision.Indicators!.RelativeVolume!.Value,
            trigger, first?.Start);
    }
}
