using Application.DTOs;
using Application.Interfaces;
using Microsoft.Extensions.Logging;
using Nest;

namespace Infrastructure.Services
{
    public class PopularSearchService : IPopularSearchService
    {
        private readonly IElasticClient _elasticsearchClient;
        private readonly ICacheService _cacheService;
        private readonly ISearchTrendReadModel _searchTrendReadModel;
        private readonly ILogger<PopularSearchService> _logger;
        private readonly TimeProvider _timeProvider;

        public PopularSearchService(
            IElasticClient elasticsearchClient,
            ICacheService cacheService,
            ISearchTrendReadModel searchTrendReadModel,
            ILogger<PopularSearchService> logger,
            TimeProvider? timeProvider = null)
        {
            _elasticsearchClient = elasticsearchClient;
            _cacheService = cacheService;
            _searchTrendReadModel = searchTrendReadModel;
            _logger = logger;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<List<PopularSearchDto>> GetPopularSearchesAsync(int limit = 10, TimeSpan? timeWindow = null)
        {
            var window = timeWindow ?? TimeSpan.FromHours(24);
            if (limit <= 0 || window <= TimeSpan.Zero) return [];
            var cacheKey = $"popular_searches_v3_{limit}_{window.Ticks}";

            var cached = await _cacheService.GetAsync<List<PopularSearchDto>>(cacheKey);
            if (cached != null) return cached;

            try
            {
                var endTime = SearchTrendWindow.End(_timeProvider.GetUtcNow());
                var streamResults = await _searchTrendReadModel.GetPopularSearchesAsync(limit, window, endTime);
                if (streamResults.Count > 0)
                {
                    await _cacheService.SetAsync(cacheKey, streamResults, TimeSpan.FromMinutes(1));
                    return streamResults;
                }

                var counts = await GetCountsBetweenAsync(endTime - window, endTime);
                if (counts == null) return [];
                var popularSearches = SearchTrendRanking.Popular(counts, limit, endTime);

                if (popularSearches.Count > 0)
                {
                    await _cacheService.SetAsync(cacheKey, popularSearches, TimeSpan.FromMinutes(5));
                }

                return popularSearches;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving popular searches");
                return [];
            }
        }

        public async Task<List<PopularSearchDto>> GetTrendingSearchesAsync(int limit = 5)
        {
            if (limit <= 0) return [];

            try
            {
                var endTime = SearchTrendWindow.End(_timeProvider.GetUtcNow());
                var streamResults = await _searchTrendReadModel.GetTrendingSearchesAsync(limit, endTime);
                if (streamResults.Count > 0) return streamResults;

                var currentStart = endTime.AddHours(-6);
                var current = await GetCountsBetweenAsync(currentStart, endTime);
                if (current == null || current.Count == 0) return [];

                var previous = await GetCountsBetweenAsync(currentStart.AddHours(-6), currentStart);
                return previous == null ? [] : SearchTrendRanking.Trending(current, previous, limit, endTime);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving trending searches");
                return [];
            }
        }

        // A failed page cannot be treated as an empty period: that would inflate every delta.
        private async Task<Dictionary<string, long>?> GetCountsBetweenAsync(DateTime startTime, DateTime endTime)
        {
            var counts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            CompositeKey? after = null;
            do
            {
                var response = await _elasticsearchClient.SearchAsync<object>(s => s
                    .Index("jerrygram-events-*")
                    .Size(0)
                    .AllowPartialSearchResults(false)
                    .Query(q => q.Bool(b => b.Filter(
                        f => f.DateRange(r => r
                            .Field("@timestamp")
                            .GreaterThanOrEquals(startTime)
                            .LessThan(endTime)),
                        f => f.Bool(bb => bb
                            .Should(
                                sh => sh.Term("kafka_topic", "search-events"),
                                sh => sh.Term("kafka_topic.keyword", "search-events"),
                                sh => sh.Term("event_category.keyword", "search"),
                                sh => sh.Term("event_category", "search"))
                            .MinimumShouldMatch(1)))))
                    .Aggregations(a => a.Composite("popular_terms", c => c
                        .Size(1000)
                        .Sources(sources => sources.Terms("term", t => t.Field("searchTerm.keyword")))
                        .After(after))));

                var terms = response.Aggregations?.Composite("popular_terms");
                if (!response.IsValid || response.TimedOut || response.Shards?.Failed > 0 || terms?.Buckets == null)
                {
                    _logger.LogWarning("Search aggregation failed: {Reason}",
                        response.ServerError?.Error?.Reason ?? response.OriginalException?.Message ?? "Incomplete response");
                    return null;
                }

                foreach (var bucket in terms.Buckets)
                {
                    if (!bucket.Key.TryGetValue("term", out string rawTerm) || bucket.DocCount == null) return null;
                    var term = SearchTrendRanking.Normalize(rawTerm);
                    if (term.Length == 0) continue;
                    counts[term] = counts.GetValueOrDefault(term) + bucket.DocCount.Value;
                }

                if (terms.AfterKey != null && Equals(terms.AfterKey["term"], after?["term"]))
                {
                    _logger.LogWarning("Search aggregation returned a repeated pagination key");
                    return null;
                }

                after = terms.AfterKey;
            } while (after != null);

            return counts;
        }
    }
}
