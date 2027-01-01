using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class EsOhlcvProvenanceTests
{
    [Fact]
    public void ReadsExactlyTheSelectedCandlesAcrossContracts()
    {
        using var sample = new Sample();
        var result = sample.Read();
        Assert.Equal(4, result.Candles.Count);
        Assert.Equal(["ESH1", "ESM1"], result.Partitions.Select(item => item.ContractId));
        Assert.Equal(["111", "222"], result.Partitions.Select(item => item.InstrumentId));
        Assert.Equal(Sample.Hash(File.ReadAllBytes(sample.Replay)), result.ReplaySha256);
    }

    [Theory]
    [InlineData("remove", "ESH1")]
    [InlineData("insert", "ESM1")]
    [InlineData("modify", "ESH1")]
    public void RejectsReplayRowsNotExactlyEqualToTheSelectedSource(string change, string contract)
    {
        using var sample = new Sample();
        var rows = File.ReadAllLines(sample.Replay).ToList();
        switch (change)
        {
            case "remove": rows.RemoveAt(2); break;
            case "insert":
                // Minute valide hors de la première séance, avant le début du second contrat.
                rows.Insert(3, rows[1].Replace("00:00:00", "00:02:00").Replace("00:01:00", "00:03:00"));
                break;
            case "modify": rows[1] = rows[1].Replace("100.000000000", "101.000000000"); break;
        }
        File.WriteAllLines(sample.Replay, rows);
        var error = Assert.Throws<InvalidDataException>(() => sample.Read());
        Assert.StartsWith($"Rejeu différent des partitions : {contract},", error.Message);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void RejectsDuplicateOrReversedTimesBeforeCheckingPartitions(bool duplicate, int line)
    {
        using var sample = new Sample();
        var rows = File.ReadAllLines(sample.Replay).ToList();
        if (duplicate) rows.Insert(2, rows[1]);
        else rows[1] = rows[1].Replace("00:00:00", "23:59:00");
        File.WriteAllLines(sample.Replay, rows);
        var error = Assert.Throws<FormatException>(() => sample.Read());
        Assert.Contains($"hors ordre ligne {line}.", error.Message);
    }

    [Fact]
    public void RejectsChangedSourceEvenIfTheReplayIsUnchanged()
    {
        using var sample = new Sample();
        File.AppendAllText(Path.Combine(sample.RawRoot, "ESH1.csv"), "tampering");
        Assert.Throws<InvalidDataException>(() => sample.Read());
    }

    [Fact]
    public void RejectsMatchingHashWhenNormalizationDoesNotMatchTheRawValues()
    {
        using var sample = new Sample();
        var normalized = Path.Combine(sample.NormalizedRoot, "ESH1", "ohlcv-1m.csv");
        File.WriteAllText(normalized, File.ReadAllText(normalized).Replace("100.000000000", "101.000000000"));
        sample.UpdateManifest("ESH1", "normalizedSha256", Sample.Hash(File.ReadAllBytes(normalized)));
        Assert.Throws<InvalidDataException>(() => sample.Read());
    }

    [Fact]
    public void RejectsWrongStatusIdentityAndWrongRollContract()
    {
        using var sample = new Sample();
        var wrongStatus = sample.Status with { Segments = sample.Status.Segments.Select(s => s with { InstrumentId = "999" }).ToArray() };
        Assert.Throws<InvalidDataException>(() => sample.Read(status: wrongStatus));
        var wrongRolls = sample.Segments.Select(s => s with { ContractId = "ESH1" }).ToArray();
        Assert.Throws<InvalidDataException>(() => sample.Read(segments: wrongRolls));
        var extra = sample.Status.Segments[0] with { ContractId = "ESM1" };
        var ambiguous = sample.Status with { Segments = sample.Status.Segments.Append(extra).ToArray() };
        Assert.Throws<InvalidDataException>(() => sample.Read(status: ambiguous));
    }

    [Fact]
    public void RejectsOffTickPricesEvenWhenFilesAndHashesAgree()
    {
        using var sample = new Sample();
        var raw = Path.Combine(sample.RawRoot, "ESH1.csv");
        var normalized = Path.Combine(sample.NormalizedRoot, "ESH1", "ohlcv-1m.csv");
        foreach (var path in new[] { raw, normalized, sample.Replay })
            File.WriteAllText(path, File.ReadAllText(path).Replace("100.000000000", "100.100000000"));
        sample.UpdateManifest("ESH1", "sourceSha256", Sample.Hash(File.ReadAllBytes(raw)));
        sample.UpdateManifest("ESH1", "normalizedSha256", Sample.Hash(File.ReadAllBytes(normalized)));
        Assert.Throws<InvalidDataException>(() => sample.Read());
    }

    [Fact]
    public void RejectsIncorrectManifestAndCoverage()
    {
        using var sample = new Sample();
        sample.UpdateManifest("ESH1", "rowCount", 100);
        Assert.Throws<InvalidDataException>(() => sample.Read());
    }

    [Fact]
    public void RejectsSourceBarsDuringPauseEvenIfExcludedFromReplay()
    {
        using var sample = new Sample();
        var first = sample.Sessions[0];
        var sessions = new[] { first with { Breaks = [new EsReplayBreak(first.OpenUtc.AddMinutes(1), first.CloseUtc)] }, sample.Sessions[1] };
        Assert.Throws<InvalidDataException>(() => sample.Read(sessions: sessions));
        sample.RemoveSecondReplayBar();
        Assert.Throws<InvalidDataException>(() => sample.Read(sessions: sessions));
    }

    [Fact]
    public void RejectsSourceBarAtClosingBoundary()
    {
        using var sample = new Sample();
        var first = sample.Sessions[0];
        var sessions = new[] { first with { CloseUtc = first.OpenUtc.AddMinutes(1) }, sample.Sessions[1] };
        sample.RemoveSecondReplayBar();
        Assert.Throws<InvalidDataException>(() => sample.Read(sessions: sessions));
    }

    private sealed class Sample : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "qf-provenance-" + Guid.NewGuid().ToString("N"));
        private const string NormalizedHeader = "open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume";
        private const string RawHeader = "ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol";
        public string RawRoot => Path.Combine(_root, "raw");
        public string NormalizedRoot => Path.Combine(_root, "normalized");
        public string Replay => Path.Combine(_root, "replay.csv");
        public EsReplaySession[] Sessions { get; }

        public void RemoveSecondReplayBar()
        {
            var rows = File.ReadAllLines(Replay).ToList();
            rows.RemoveAt(2);
            File.WriteAllLines(Replay, rows);
        }
        public EsOhlcvContractSegment[] Segments { get; }
        public EsStatusEvidenceManifest Status { get; }

        public Sample()
        {
            Directory.CreateDirectory(RawRoot);
            var start = DateTimeOffset.Parse("2021-01-03T00:00:00Z");
            var next = start.AddDays(1);
            Sessions = [new(start, start.AddMinutes(2), start.AddMinutes(1)), new(next, next.AddMinutes(2), next.AddMinutes(1))];
            Segments = [new("ESH1", start, next), new("ESM1", next, next.AddDays(1))];
            Status = new("Databento GLBX.MDP3", "AssumedCompleteStatusFeed", [
                new("ESH1", "111", start, next, new string('a', 64)),
                new("ESM1", "222", next, next.AddDays(1), new string('b', 64))]);
            var first = WritePartition("ESH1", "111", start, next);
            var second = WritePartition("ESM1", "222", next, next.AddDays(1));
            File.WriteAllText(Replay, NormalizedHeader + "\r\n" + string.Join("\r\n", first.Concat(second)) + "\r\n");
        }

        public EsOhlcvProvenanceResult Read(
            IReadOnlyList<EsReplaySession>? sessions = null,
            IReadOnlyList<EsOhlcvContractSegment>? segments = null,
            EsStatusEvidenceManifest? status = null
        ) => EsOhlcvProvenance.ValidateAndRead(Replay, NormalizedRoot, RawRoot, sessions ?? Sessions, segments ?? Segments, status ?? Status);

        public void UpdateManifest(string contract, string key, object value)
        {
            var path = Path.Combine(NormalizedRoot, contract, "manifest.json");
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path))!;
            data[key] = JsonSerializer.SerializeToElement(value);
            File.WriteAllText(path, JsonSerializer.Serialize(data));
        }

        public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        private string[] WritePartition(
            string contract,
            string id,
            DateTimeOffset start,
            DateTimeOffset end
        ) {
            string Stamp(DateTimeOffset t) => t.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            var raw = new List<string> { RawHeader };
            var normalized = new List<string>();
            for (var minute = 0; minute < 2; minute++)
            {
                var open = start.AddMinutes(minute);
                var close = open.AddMinutes(1);
                raw.Add($"{Stamp(open)[..^1]}.000000000Z,33,1,{id},100.000000000,101.000000000,99.000000000,100.000000000,10,{contract}");
                normalized.Add($"{Stamp(open)},{Stamp(close)},{Stamp(close)},100.000000000,101.000000000,99.000000000,100.000000000,10");
            }
            var rawPath = Path.Combine(RawRoot, contract + ".csv");
            var directory = Path.Combine(NormalizedRoot, contract);
            Directory.CreateDirectory(directory);
            var normPath = Path.Combine(directory, "ohlcv-1m.csv");
            File.WriteAllText(rawPath, string.Join("\r\n", raw) + "\r\n", new UTF8Encoding(false));
            File.WriteAllText(normPath, NormalizedHeader + "\r\n" + string.Join("\r\n", normalized) + "\r\n", new UTF8Encoding(false));
            var manifest = new { format = "qf.ohlcv-csv.v1", instrument = "CME:" + contract, rootSymbol = "ES", rawSymbol = contract,
                assetClass = "future", exchange = "CME", currency = "USD", priceUnit = "index_point", tickSize = "0.25",
                volumeUnit = "contracts", interval = "PT1M", source = "Databento", dataset = "GLBX.MDP3", publisherId = 1,
                instrumentId = id, adjustment = "none", startUtc = Stamp(start), endUtc = Stamp(end),
                availabilityAssumption = "bar_close_assumed_not_vendor_verified", sourceTimestamp = "minute_start_utc",
                sourceSha256 = Hash(File.ReadAllBytes(rawPath)), normalizedSha256 = Hash(File.ReadAllBytes(normPath)),
                rowCount = 2, conversion = "normaliser-databento-es-v1" };
            File.WriteAllText(Path.Combine(directory, "manifest.json"), JsonSerializer.Serialize(manifest));
            return normalized.ToArray();
        }

        public void Dispose() => Directory.Delete(_root, recursive: true);
    }
}
