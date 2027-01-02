using System.Globalization;
using System.Text.Json;
using static QuantForge.Application.ExplorationSupport;

namespace QuantForge.Application;

/// <summary>Produit cartésien indexable. Seuls les axes et les rangs exclus sont conservés.</summary>
internal sealed class ParameterSpace
{
    internal const string Version = "qf.parameter-grid.v1";
    private const int MaxAxisLength = 1_000_000;
    private static readonly string[] _exits = ["Close", "Time60", "Trailing", "Target2R"];
    private static readonly string[] _fills = ["MinuteLow", "StopPrice"];
    internal sealed record RiskProfile(
        string Id,
        decimal RiskBudgetUsd,
        decimal DailyLossUsd,
        decimal WeeklyLossUsd,
        decimal DrawdownFraction
    );
    private sealed record Comparison(string Left, string Operator, string Right);
    private RiskProfile[] _profiles = [];
    private readonly AxisComparison? _comparison;
    private readonly Comparison? _comparisonRule;
    public long ExcludedCount { get; }
    private readonly long[] _skips;
    private readonly Dictionary<string, long> _strides = new();

    public Dictionary<string, decimal[]> Axes { get; } = new();
    public long[] Excluded { get; }
    public long Count { get; }

    private sealed record Range(decimal Start, decimal Stop, decimal Step);
    private sealed record Grid(
        string Version,
        string Definition,
        Dictionary<string, JsonElement> Parameters,
        Dictionary<string, JsonElement>[]? Exclude = null,
        Comparison? Constraint = null,
        bool IncludeSessions = false,
        string? Detail = null
    );

    public static bool Matches(JsonElement root) => root.GetProperty("version").GetString() == Version;

    public static (ParameterSpace Space, bool Sessions, string? Detail) Read(JsonElement root, string strategy)
    {
        var grid = root.Deserialize<Grid>(Json)!;
        if (grid.Parameters is not { Count: > 0 })
            throw new InvalidDataException("Au moins un axe est requis.");
        string[] names = strategy switch
        {
            "ORB" => ["triggerTicks", "minimumRelativeVolume", "stopAtrFraction", "maxCandidates",
                "riskPerTradeEur", "maxOpenRiskEur", "slippageBps", "stopFill", "exitMode", "drawdownLimitEnabled"],
            "ICT" => ["minimumAtrPoints", "wickDistanceAtr", "oppositeWickAtr",
                "riskProfile", "exitSlippageTicks", "drawdownLimitEnabled"],
            "Ichimoku" => ["riskBudgetUsd", "exitSlippageTicks", "riskProfile", "drawdownLimitEnabled"],
            _ => throw new InvalidDataException("Stratégie sans axes paramétriques.")
        };
        foreach (var key in grid.Parameters.Keys)
            if (!names.Contains(key)) throw new InvalidDataException($"Axe inconnu pour {strategy} : {key}.");
        if (strategy == "ORB" && (!grid.Parameters.ContainsKey("triggerTicks") ||
            !grid.Parameters.ContainsKey("minimumRelativeVolume")))
            throw new InvalidDataException("ORB exige triggerTicks et minimumRelativeVolume.");
        if (grid.Parameters.ContainsKey("riskProfile") && (grid.Parameters.ContainsKey("riskBudgetUsd") ||
            !grid.Parameters.ContainsKey("drawdownLimitEnabled")))
            throw new InvalidDataException("Un profil exige un verrou explicite et contient déjà son budget.");
        if (grid.Parameters.ContainsKey("riskPerTradeEur") != grid.Parameters.ContainsKey("maxOpenRiskEur"))
            throw new InvalidDataException("Fournir ensemble le risque par transaction et le plafond ouvert.");
        return (new(grid, names), grid.IncludeSessions, grid.Detail);
    }

    private ParameterSpace(Grid grid, string[] names)
    {
        foreach (var name in names)
        {
            if (!grid.Parameters.TryGetValue(name, out var input)) continue;
            // Éviter les traces différentes pour 1.50 issu d’un intervalle et 1.5 fourni en liste.
            if (input.ValueKind == JsonValueKind.Array && input.GetArrayLength() > MaxAxisLength)
                throw new InvalidDataException("Axe trop long.");
            var values = ReadAxis(name, input).ToArray();
            if (values.Length == 0 || values.Distinct().Count() != values.Length)
                throw new InvalidDataException($"Axe vide ou dupliqué : {name}.");
            foreach (var value in values)
            {
                var valid = name switch
                {
                    "triggerTicks" or "maxCandidates" => value is > 0 and <= int.MaxValue && decimal.IsInteger(value),
                    "exitSlippageTicks" => value is >= 0 and <= int.MaxValue && decimal.IsInteger(value),
                    "minimumAtrPoints" or "riskBudgetUsd" => value >= 0,
                    "slippageBps" => value is >= 0 and < 10000,
                    "riskProfile" or "drawdownLimitEnabled" or "exitMode" or "stopFill" => true,
                    _ => value > 0
                };
                if (!valid) throw new InvalidDataException($"Valeur invalide pour {name} : {value}.");
            }
            Axes.Add(name, values);
        }

        long product = 1;
        foreach (var (key, values) in Axes.Reverse())
        {
            _strides.Add(key, product);
            product = checked(product * values.Length);
        }
        var rawCount = product;
        _comparisonRule = grid.Constraint;
        if (Axes.ContainsKey("riskPerTradeEur"))
            _comparisonRule ??= new("riskPerTradeEur", "<=", "maxOpenRiskEur");
        if (_comparisonRule is { } rule)
        {
            if (string.IsNullOrEmpty(rule.Left) || string.IsNullOrEmpty(rule.Right) ||
                !Axes.ContainsKey(rule.Left) || !Axes.ContainsKey(rule.Right) ||
                rule is not ({ Left: "riskPerTradeEur", Operator: "<" or "<=", Right: "maxOpenRiskEur" }
                    or { Left: "wickDistanceAtr", Right: "oppositeWickAtr" }))
                throw new InvalidDataException("Contrainte incompatible avec ces axes.");
            _comparison = new(Axes[rule.Left], Axes[rule.Right], rule.Operator, _strides[rule.Right]);
            product = product / _comparison.RawPairs * _comparison.ValidPairs;
        }
        var excluded = new SortedSet<long>();
        foreach (var tuple in grid.Exclude ?? [])
        {
            if (tuple is null || tuple.Count != Axes.Count)
                throw new InvalidDataException("Chaque exclusion doit préciser tous les axes.");
            long rank = 0;
            foreach (var (key, values) in Axes)
            {
                var index = tuple.TryGetValue(key, out var value) ? Array.IndexOf(values, Encode(key, value)) : -1;
                if (index < 0)
                    throw new InvalidDataException($"Exclusion hors de l’axe {key}.");
                rank += index * _strides[key];
            }
            if (!excluded.Add(_comparison?.Filter(rank) ?? rank)) throw new InvalidDataException("Exclusion répétée.");
        }
        Count = product - excluded.Count;
        if (Count == 0 || Count > int.MaxValue)
            throw new InvalidDataException("Nombre d’essais hors des limites du catalogue (1 à 2 147 483 647).");
        ExcludedCount = rawCount - Count;
        Excluded = excluded.ToArray();
        _skips = Excluded.Select((rank, index) => rank - index).ToArray();
    }

    // Recherche du rang brut en tenant compte des exclusions consécutives.
    public long Rank(long index)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        int low = 0, high = _skips.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (_skips[middle] <= index) low = middle + 1;
            else high = middle;
        }
        return _comparison?.Expand(index + low) ?? index + low;
    }

    public decimal Value(string name, long rank, decimal fallback) =>
        Axes.TryGetValue(name, out var values) ? values[rank / _strides[name] % values.Length] : fallback;

    private IEnumerable<decimal> ReadAxis(string name, JsonElement input)
    {
        if (name == "riskProfile")
        {
            _profiles = input.Deserialize<RiskProfile[]>(Json) ?? throw new InvalidDataException("Profils absents.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var profile in _profiles)
            {
                if (profile is null || string.IsNullOrWhiteSpace(profile.Id) || !ids.Add(profile.Id) ||
                    profile.RiskBudgetUsd <= 0 || profile.DailyLossUsd <= 0 || profile.WeeklyLossUsd <= 0 ||
                    profile.DrawdownFraction is <= 0 or > 1)
                    throw new InvalidDataException("Profil de risque invalide ou identifiant répété.");
            }
            if (_profiles.DistinctBy(p => p with { Id = "" }).Count() != _profiles.Length)
                throw new InvalidDataException("Profils de risque équivalents.");
            return Enumerable.Range(0, _profiles.Length).Select(i => (decimal)i);
        }
        if (name is not ("drawdownLimitEnabled" or "stopFill" or "exitMode"))
            return Values(input).Select(Canonical);
        if (input.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Liste requise pour {name}.");
        return input.EnumerateArray().Select(value => Encode(name, value));
    }

    private decimal Encode(string name, JsonElement value)
    {
        if (name == "drawdownLimitEnabled") return value.GetBoolean() ? 1 : 0;
        if (name == "riskProfile")
        {
            var id = value.GetString();
            return Array.FindIndex(_profiles, p => p.Id == id);
        }
        if (name is not ("stopFill" or "exitMode")) return value.GetDecimal();
        var index = Array.IndexOf(Choices(name), value.GetString());
        if (index < 0) throw new InvalidDataException($"Choix inconnu pour {name}.");
        return index;
    }

    private static string[] Choices(string name) => name == "stopFill" ? _fills : _exits;

    public int Coordinate(string name, long rank) => (int)(rank / _strides[name] % Axes[name].Length);

    public string Choice(string name, long rank, string fallback) =>
        Axes.ContainsKey(name) ? Choices(name)[(int)Value(name, rank, 0)] : fallback;

    public bool DrawdownEnabled(long rank, bool fallback) =>
        Value("drawdownLimitEnabled", rank, fallback ? 1 : 0) == 1;

    public RiskProfile? Profile(long rank) =>
        _profiles.Length == 0 ? null : _profiles[(int)Value("riskProfile", rank, 0)];

    public object Identity => new { Axes, Excluded, profiles = _profiles, comparison = _comparisonRule };

    public Dictionary<string, object> Scenario(long rank)
    {
        var result = new Dictionary<string, object>();
        foreach (var key in Axes.Keys)
            result.Add(key, key switch
            {
                "drawdownLimitEnabled" => DrawdownEnabled(rank, false),
                "riskProfile" => Profile(rank)!.Id,
                "stopFill" or "exitMode" => Choice(key, rank, ""),
                _ => Value(key, rank, 0)
            });
        return result;
    }

    private static decimal Canonical(decimal value) => decimal.Parse(
        value.ToString("G29", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static IEnumerable<decimal> Values(JsonElement input)
    {
        if (input.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in input.EnumerateArray()) yield return item.GetDecimal();
            yield break;
        }
        var range = input.Deserialize<Range>(Json);
        if (range is null || range.Step <= 0 || range.Stop < range.Start)
            throw new InvalidDataException("Intervalle croissant et pas strictement positif requis.");
        var current = range.Start;
        for (var i = 0; current <= range.Stop; i++)
        {
            if (i >= MaxAxisLength) throw new InvalidDataException("Axe trop long.");
            yield return current;
            if (current == range.Stop) yield break;
            var next = current + range.Step;
            if (next <= current) throw new InvalidDataException("Pas trop petit pour la précision décimale.");
            current = next;
        }
    }
}
