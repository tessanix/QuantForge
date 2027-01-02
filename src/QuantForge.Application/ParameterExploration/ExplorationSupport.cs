using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuantForge.Backtesting.Exploration;

namespace QuantForge.Application;

internal static class ExplorationSupport
{
    public static JsonSerializerOptions Json { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static T Load<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)
        ?? throw new JsonException("Entrée de la grille absente.");

    public static byte[] SerializeTrace<T>(T report) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(report, Json) + Environment.NewLine);

    public static IEnumerable<TrialBatch<T>> Batches<T>(
        IEnumerable<Trial<T>> trials,
        string planId,
        string preparationId)
    {
        foreach (var group in trials.Chunk(64))
        {
            var id = Fingerprint(new { planId, preparationId, ordinals = group.Select(t => t.Key.Ordinal) });
            yield return new(planId, id, preparationId, group);
        }
    }

    // Schémas typés et ordre de déclaration fixes en v1. 1, 1.0 et 1.00 ont la même identité.
    private static readonly JsonSerializerOptions _canonical = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new CanonicalDecimal() }
    };

    private sealed class CanonicalDecimal : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDecimal();

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            writer.WriteRawValue(value.ToString("G29", CultureInfo.InvariantCulture));
    }

    public static string Fingerprint<T>(T value) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, _canonical)));

    // Clé de regroupement entre plans. L'ordinal et le format du plan restent propres à la tentative.
    public static string EconomicId<T>(string stage, T evaluation, int? seed) =>
        "qf.economic.v1:" + Fingerprint(new { stage, evaluation, seed });
}
