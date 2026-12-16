using System.Text.Json;
using System.Text.Json.Serialization;
using Application.DTOs;
using Application.Interfaces;
using Elasticsearch.Net;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Nest;
using Xunit;

namespace Infrastructure.Tests;

public class PopularSearchServiceTests
{
    private static readonly DateTime EndTime = new(2026, 5, 9, 14, 27, 31, 123, DateTimeKind.Utc);
    private readonly List<JsonElement> _requests = [];
    private readonly FakeSearchTrendReadModel _stream = new();

    [Fact]
    public async Task GetPopularSearchesAsync_FiltersSearchEventsWithKafkaTopicFields()
    {
        var service = CreateService(
            Page([(" ", 100), (" KAFKA ", 2), ("beta", 2)], after: "beta"),
            Page([("gamma", 2), ("kafka", 1)]));

        var results = await service.GetPopularSearchesAsync(2, TimeSpan.FromHours(24));

        Assert.Equal(["kafka", "beta"], results.Select(r => r.SearchTerm));
        Assert.Equal([3L, 2L], results.Select(r => r.Count));
        Assert.Equal([1, 2], results.Select(r => r.Rank));
        Assert.All(results, r =>
        {
            Assert.Equal(EndTime, r.LastSearched);
            Assert.Equal("stable", r.Category);
        });
        Assert.Equal(EndTime, _stream.AsOfUtc);
        Assert.Equal(2, _requests.Count);
        Assert.All(_requests, request => AssertRange(request, EndTime.AddHours(-24), EndTime));
        var query = _requests[0].GetRawText();
        Assert.Contains("\"kafka_topic\":{\"value\":\"search-events\"}", query);
        Assert.Contains("\"kafka_topic.keyword\":{\"value\":\"search-events\"}", query);
        Assert.Contains("\"event_category.keyword\":{\"value\":\"search\"}", query);
        Assert.Contains("\"event_category\":{\"value\":\"search\"}", query);
        Assert.Contains("\"field\":\"searchTerm.keyword\"", query);
        Assert.Contains("\"after\":{\"term\":\"beta\"}", _requests[1].GetRawText());
    }

    [Fact]
    public async Task GetTrendingSearchesAsync_RanksAllPagesByPositiveDeltaThenCountThenTerm()
    {
        var service = CreateService(
            Page([(" Merge ", 4), ("Alpha", 6), ("a", 100), ("b", 100), ("c", 100),
                ("d", 100), ("e", 100), ("f", 100), ("g", 100), ("h", 100)], after: "h"),
            Page([("merge", 6), ("omega", 6), ("spike", 8), ("steady", 104)], after: "steady"),
            Page([]),
            Page([("MERGE", 5), ("a", 101), ("alpha", 1), ("b", 100), ("c", 100),
                ("d", 100), ("e", 100), ("f", 100), ("g", 100), ("h", 100)], after: "h"),
            Page([("omega", 1), ("steady", 103)]));

        var results = await service.GetTrendingSearchesAsync(4);

        Assert.Equal(["spike", "merge", "alpha", "omega"], results.Select(r => r.SearchTerm));
        Assert.Equal([8L, 10L, 6L, 6L], results.Select(r => r.Count));
        Assert.Equal([1, 2, 3, 4], results.Select(r => r.Rank));
        Assert.All(results, r =>
        {
            Assert.Equal(EndTime, r.LastSearched);
            Assert.Equal("rising", r.Category);
        });
        Assert.Equal(EndTime, _stream.AsOfUtc);
        Assert.Equal(5, _requests.Count);
        var boundary = EndTime.AddHours(-6);
        Assert.All(_requests.Take(3), request => AssertRange(request, boundary, EndTime));
        Assert.All(_requests.Skip(3), request => AssertRange(request, EndTime.AddHours(-12), boundary));
        Assert.DoesNotContain("\"after\":", _requests[3].GetRawText());
    }

    [Fact]
    public async Task GetTrendingSearchesAsync_ExcludesFlatAndDecliningTermsBeforeRanking()
    {
        var service = CreateService(
            Page([("down", 10), ("flat", 9), ("up", 3)]),
            Page([("down", 11), ("flat", 9), ("up", 2)]));

        var result = Assert.Single(await service.GetTrendingSearchesAsync());

        Assert.Equal("up", result.SearchTerm);
        Assert.Equal(1, result.Rank);
    }

    [Fact]
    public async Task GetPopularSearchesAsync_DiscardsResultsWhenCursorDoesNotAdvance()
    {
        var page = Page([("kafka", 3)], after: "kafka");
        var service = CreateService(page, page, Page([]));

        Assert.Empty(await service.GetPopularSearchesAsync());
        Assert.Equal(2, _requests.Count);
    }

    [Fact]
    public async Task GetTrendingSearchesAsync_EmptyPreviousWindowCountsAsZero()
    {
        var service = CreateService(Page([("kafka", 3)]), Page([]));

        var result = Assert.Single(await service.GetTrendingSearchesAsync());

        Assert.Equal("kafka", result.SearchTerm);
        Assert.Equal(3, result.Count);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task GetTrendingSearchesAsync_DiscardsIncompletePreviousWindow(bool timedOut, int failedShards)
    {
        var service = CreateService(
            Page([("kafka", 3)]),
            Page([("alpha", 2)], after: "alpha"),
            Page([], timedOut: timedOut, failedShards: failedShards));

        Assert.Empty(await service.GetTrendingSearchesAsync());
        Assert.Equal(3, _requests.Count);
    }

    [Fact]
    public async Task GetTrendingSearchesAsync_FailedPreviousRequestDoesNotPromoteCurrentTerms()
    {
        var service = CreateService(Page([("kafka", 3)]), null);

        Assert.Empty(await service.GetTrendingSearchesAsync());
        Assert.Equal(2, _requests.Count);
    }

    [Fact]
    public async Task GetPopularSearchesAsync_PrefersStreamReadModelBeforeElasticsearchFallback()
    {
        _stream.Popular = [new() { SearchTerm = "kafka", Count = 5, Rank = 1, LastSearched = EndTime }];
        var service = CreateService();

        var result = Assert.Single(await service.GetPopularSearchesAsync());

        Assert.Equal("kafka", result.SearchTerm);
        Assert.Equal(5, result.Count);
        Assert.Empty(_requests);
    }

    [Fact]
    public async Task GetTrendingSearchesAsync_PrefersStreamReadModelBeforeElasticsearchFallback()
    {
        _stream.Trending = [new() { SearchTerm = "redis", Count = 4, Rank = 1, Category = "rising" }];
        var service = CreateService();

        var result = Assert.Single(await service.GetTrendingSearchesAsync());

        Assert.Equal("redis", result.SearchTerm);
        Assert.Empty(_requests);
    }

    private static void AssertRange(JsonElement request, DateTime start, DateTime end)
    {
        var range = request.GetProperty("query").GetProperty("bool").GetProperty("filter")[0]
            .GetProperty("range").GetProperty("@timestamp");
        Assert.Equal(start, range.GetProperty("gte").GetDateTime());
        Assert.Equal(end, range.GetProperty("lt").GetDateTime());
        Assert.False(range.TryGetProperty("lte", out _));
    }

    private PopularSearchService CreateService(params byte[]?[] pages)
    {
        var settings = new ConnectionSettings(new PagedConnection(pages))
            .DisableDirectStreaming()
            .OnRequestCompleted(call =>
            {
                if (call.RequestBodyInBytes is { Length: > 0 } body)
                    _requests.Add(JsonSerializer.Deserialize<JsonElement>(body));
            });
        return new PopularSearchService(
            new ElasticClient(settings), new NullCacheService(), _stream,
            NullLogger<PopularSearchService>.Instance, new FixedTimeProvider());
    }

    private static byte[] Page((string Term, long Count)[] entries, string? after = null,
        bool timedOut = false, int failedShards = 0) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            took = 1,
            timed_out = timedOut,
            _shards = new { total = 1, successful = 1 - failedShards, failed = failedShards },
            aggregations = new
            {
                popular_terms = new
                {
                    after_key = after == null ? null : new { term = after },
                    buckets = entries.Select(e => new { key = new { term = e.Term }, doc_count = e.Count })
                }
            }
        }, new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });

    private sealed class PagedConnection(byte[]?[] pages) : InMemoryConnection
    {
        private readonly Queue<byte[]?> _pages = new(pages);

        public override Task<TResponse> RequestAsync<TResponse>(RequestData requestData, CancellationToken cancellationToken)
        {
            if (requestData.PostData == null)
                return base.RequestAsync<TResponse>(requestData, cancellationToken);

            var page = _pages.Dequeue();
            var connection = new InMemoryConnection(page ?? "{}"u8.ToArray(), page == null ? 500 : 200);
            return connection.RequestAsync<TResponse>(requestData, cancellationToken);
        }
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(EndTime).AddTicks(9876);
    }

    private sealed class NullCacheService : ICacheService
    {
        public Task<T?> GetAsync<T>(string key) where T : class => Task.FromResult<T?>(null);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null) where T : class => Task.CompletedTask;

        public Task RemoveAsync(string key) => Task.CompletedTask;

        public void RemoveByPattern(string pattern)
        {
        }
    }

    private sealed class FakeSearchTrendReadModel : ISearchTrendReadModel
    {
        public List<PopularSearchDto> Popular { get; set; } = [];
        public List<PopularSearchDto> Trending { get; set; } = [];
        public DateTime? AsOfUtc { get; private set; }

        public Task<List<PopularSearchDto>> GetPopularSearchesAsync(int limit, TimeSpan timeWindow, DateTime? asOfUtc = null)
        {
            AsOfUtc = asOfUtc;
            return Task.FromResult(Popular.Take(limit).ToList());
        }

        public Task<List<PopularSearchDto>> GetTrendingSearchesAsync(int limit, DateTime? asOfUtc = null)
        {
            AsOfUtc = asOfUtc;
            return Task.FromResult(Trending.Take(limit).ToList());
        }
    }
}
