using System.Net;
using System.Text;
using QuantForge.Infrastructure.MarketData;
using Xunit;

namespace QuantForge.Tests;

public sealed class AlpacaHistoricalBarsClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, int, string> reply) : HttpMessageHandler
    {
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(reply(request, Count), Encoding.UTF8, "application/json")
            });
        }
    }

    [Fact]
    public async Task FetchesEveryPageAndExcludesTheEndBoundary()
    {
        var handler = new StubHandler((request, page) =>
        {
            var query = request.RequestUri!.Query;
            Assert.Contains("feed=sip", query);
            Assert.Contains("adjustment=raw", query);
            Assert.Contains("asof=-", query);
            if (page == 1) return """
                {"bars":{"AAPL":[{"t":"2022-01-03T14:30:00Z","o":10,"h":11,"l":9,"c":10,"v":100}]},"next_page_token":"next"}
                """;
            Assert.Contains("page_token=next", query);
            return """
                {"bars":{"AAPL":[{"t":"2022-01-03T14:31:00Z","o":10,"h":11,"l":9,"c":10,"v":100}]},"next_page_token":null}
                """;
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://data.alpaca.markets/") };
        var client = new AlpacaHistoricalBarsClient(http);
        var bars = await client.GetMinuteBarsAsync("aapl", DateTimeOffset.Parse("2022-01-03T14:30:00Z"),
            DateTimeOffset.Parse("2022-01-03T14:31:00Z"));
        Assert.Single(bars);
        Assert.Equal(2, handler.Count);
    }

    [Fact]
    public async Task RejectsRepeatedPaginationToken()
    {
        var handler = new StubHandler((_, _) => """{"bars":{},"next_page_token":"x"}""");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://data.alpaca.markets/") };
        await Assert.ThrowsAsync<InvalidDataException>(() => new AlpacaHistoricalBarsClient(http).GetMinuteBarsAsync(
            "AAPL", DateTimeOffset.Parse("2022-01-03T14:30:00Z"), DateTimeOffset.Parse("2022-01-03T14:31:00Z")));
        Assert.Equal(2, handler.Count);
    }
    [Fact]
    public async Task RejectsMissingOhlcvField()
    {
        var handler = new StubHandler((_, _) => """{"bars":{"AAPL":[{"t":"2022-01-03T14:30:00Z","o":10,"h":11,"l":9,"c":10}]},"next_page_token":null}""");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://data.alpaca.markets/") };
        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => new AlpacaHistoricalBarsClient(http).GetMinuteBarsAsync(
            "AAPL", DateTimeOffset.Parse("2022-01-03T14:30:00Z"), DateTimeOffset.Parse("2022-01-03T14:31:00Z")));
    }
}