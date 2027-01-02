using System.Security.Cryptography;
using System.Text.Json;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class AlpacaMonthlyCacheTests
{
    [Fact]
    public void ChecksTheManifestAndDigestBeforeYieldingAnyBars()
    {
        var directory = Directory.CreateTempSubdirectory("QuantForge-");
        try
        {
            var path = Path.Combine(directory.FullName, "AAA-202303.json");
            var first = new DateTimeOffset(2023, 3, 1, 5, 0, 0, TimeSpan.Zero);
            var bar = new AlpacaBar(first, 10, 11, 9, 10, 200);
            File.WriteAllText(path, AlpacaBarJson.Format([bar]));
            void Manifest(string ticker)
            {
                var metadata = new
                {
                    symbol = ticker, feed = "sip", adjustment = "raw", timeframe = "1Min",
                    start = "2023-03-01T05:00:00Z", endExclusive = "2023-04-01T04:00:00Z",
                    sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))
                };
                File.WriteAllText(path + ".meta.json", JsonSerializer.Serialize(metadata));
            }

            var bars = AlpacaMonthlyCache.Read(directory.FullName, "AAA", 3);
            Manifest("BBB");
            Assert.Throws<InvalidDataException>(() => bars.First());
            Manifest("AAA");
            Assert.Equal(first, Assert.Single(bars).Start);
            File.AppendAllText(path, " ");
            Assert.Throws<InvalidDataException>(() => bars.First());
            File.WriteAllText(path, AlpacaBarJson.Format([bar with { StartUtc = first.AddMinutes(-1) }]));
            Manifest("AAA");
            Assert.Throws<InvalidDataException>(() => bars.First());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
