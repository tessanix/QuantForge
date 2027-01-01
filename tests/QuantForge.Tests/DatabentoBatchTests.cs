using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class DatabentoBatchTests : IDisposable
{
    private readonly TemporaryWorkspace _workspace = new("qf-partitions-");
    private string Root => _workspace.PathFor(".");
    private string Plan => _workspace.PathFor("requests.json");
    private string Lot => _workspace.PathFor("normalized");
    private string Status => _workspace.PathFor("status/ESH3.csv");

    public DatabentoBatchTests()
    {
        Directory.CreateDirectory(_workspace.PathFor("ohlcv-1m"));
        Directory.CreateDirectory(_workspace.PathFor("status"));
        File.WriteAllText(Plan, """
            [{"symbol":"ESH3","start":"2023-01-03T00:00:00Z","end":"2023-01-04T00:00:00Z"}]
            """);
        File.WriteAllText(_workspace.PathFor("ohlcv-1m/ESH3.csv"), """
            ts_event,rtype,publisher_id,instrument_id,open,high,low,close,volume,symbol
            2023-01-03T00:00:00.000000000Z,33,1,123,100.00,101.00,99.00,100.25,10,ESH3
            """);
        File.WriteAllText(Status, """
            ts_recv,ts_event,rtype,publisher_id,instrument_id,action,reason,trading_event,is_trading,is_quoting,is_short_sell_restricted,symbol
            2023-01-03T00:00:00.000000000Z,2023-01-02T23:59:59.000000000Z,18,1,123,7,0,0,Y,Y,~,ESH3
            """);
    }

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public async Task CommandsPublishOnceAndDetectChangedEvidence()
    {
        var result = await ConsoleTestRunner.Run("normalize-market-data", Plan, Root, Lot);
        Assert.True(result.ExitCode == 0, result.Stderr);
        Assert.Equal(new BatchSummary(1, 1, 1), DatabentoBatch.Validate(Plan, Root, Lot));
        Assert.Throws<IOException>(() => DatabentoBatch.Normalize(Plan, Root, Lot));
        File.AppendAllText(Path.Combine(Lot, "ESH3/manifest.json"), " ");
        Assert.Equal(1, (await ConsoleTestRunner.Run("validate-market-data", Plan, Root, Lot)).ExitCode);
    }

    [Theory]
    [InlineData(",123,", ",456,")]
    [InlineData("03T00:", "04T00:")]
    public void InvalidStatusDoesNotPublish(string original, string replacement)
    {
        File.WriteAllText(Status, File.ReadAllText(Status).Replace(original, replacement));
        Assert.Throws<InvalidDataException>(() => DatabentoBatch.Normalize(Plan, Root, Lot));
        Assert.False(Directory.Exists(Lot));
        Assert.Empty(Directory.GetDirectories(Root, "*.partial-*"));
    }
}
