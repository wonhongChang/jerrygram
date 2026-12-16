using Application.Common;
using Application.DTOs;
using Application.Events;
using Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Globalization;

namespace Infrastructure.Services;

public class RedisSearchTrendReadModel : ISearchTrendReadModel, ISearchTrendWriter
{
    private readonly IDatabase _database;
    private readonly ILogger<RedisSearchTrendReadModel> _logger;
    private readonly TimeSpan _width;
    private readonly string _prefix;
    private readonly long _retentionSeconds;
    private readonly TimeProvider _clock;

    // Keep the existing fast per-term totals. Only partial buckets need the time breakdown.
    // An old aggregate without timings cannot be split reliably, even after a new write.
    private const string RecordScript = """
        local totals = redis.call('EXISTS', KEYS[1])
        local timings = redis.call('EXISTS', KEYS[2])
        if totals == 1 and timings == 0 then
            redis.call('HSET', KEYS[2], 'legacy', 1)
        end
        -- If Redis evicted just the totals, never restart them from a partial count.
        if totals == 1 or timings == 0 then
            redis.call('ZINCRBY', KEYS[1], 1, ARGV[1])
            redis.call('EXPIRE', KEYS[1], ARGV[3])
        end
        redis.call('HINCRBY', KEYS[2], ARGV[2], 1)
        redis.call('EXPIRE', KEYS[2], ARGV[3])
        """;

    public RedisSearchTrendReadModel(
        IConnectionMultiplexer redis,
        IOptions<SearchTrendStreamProcessorSettings> settings,
        IOptions<RedisCacheSettings> redisSettings,
        ILogger<RedisSearchTrendReadModel> logger,
        TimeProvider? timeProvider = null)
    {
        _database = redis.GetDatabase(redisSettings.Value.Database);
        _width = TimeSpan.FromMinutes(Math.Max(1, settings.Value.BucketMinutes));
        _prefix = redisSettings.Value.KeyPrefix;
        _retentionSeconds = (long)TimeSpan.FromHours(settings.Value.RetentionHours + 2).TotalSeconds;
        _logger = logger;
        _clock = timeProvider ?? TimeProvider.System;
    }

    public async Task RecordSearchAsync(SearchEvent searchEvent, CancellationToken cancellationToken = default)
    {
        var term = SearchTrendRanking.Normalize(searchEvent.SearchTerm);
        if (term.Length == 0) return;
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var timestamp = searchEvent.Timestamp == default
                ? _clock.GetUtcNow().UtcDateTime
                : searchEvent.Timestamp.ToUniversalTime();
            var bucket = SearchTrendWindow.Floor(timestamp, _width);
            var key = GetBucketKey(bucket);
            var millis = (timestamp - bucket).Ticks / TimeSpan.TicksPerMillisecond;
            var field = FormattableString.Invariant($"{millis}:{term}");
            await _database.ScriptEvaluateAsync(RecordScript,
                [key, key + ":times"], [term, field, _retentionSeconds]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to update Redis search trend bucket");
            throw;
        }
    }

    public async Task<List<PopularSearchDto>> GetPopularSearchesAsync(
        int limit, TimeSpan timeWindow, DateTime? asOfUtc = null)
    {
        if (limit <= 0 || timeWindow <= TimeSpan.Zero) return [];
        var end = asOfUtc ?? SearchTrendWindow.End(_clock.GetUtcNow());
        try
        {
            var (current, _) = await ReadAsync(end - timeWindow, end, end - timeWindow);
            return SearchTrendRanking.Popular(current, limit, end);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Redis popular search buckets");
            return [];
        }
    }

    public async Task<List<PopularSearchDto>> GetTrendingSearchesAsync(int limit, DateTime? asOfUtc = null)
    {
        if (limit <= 0) return [];
        var end = asOfUtc ?? SearchTrendWindow.End(_clock.GetUtcNow());
        try
        {
            var (current, previous) = await ReadAsync(end.AddHours(-12), end, end.AddHours(-6));
            return SearchTrendRanking.Trending(current, previous, limit, end);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Redis trending search buckets");
            return [];
        }
    }

    private async Task<(Dictionary<string, long> Current, Dictionary<string, long> Previous)> ReadAsync(
        DateTime start, DateTime end, DateTime split)
    {
        var counts = new SearchTrendCounts(start, end, split);
        var reads = SearchTrendWindow.Buckets(start, end, _width)
            .Select(bucket => ReadBucketAsync(bucket, counts.IsPartial(bucket, _width)));
        foreach (var (bucket, totals, timings) in await Task.WhenAll(reads))
        {
            foreach (var entry in totals)
                counts.Add(bucket, entry.Element.ToString(), (long)entry.Score);

            foreach (var field in timings)
            {
                var name = field.Name.ToString();
                var separator = name.IndexOf(':');
                if (separator < 1 || !long.TryParse(name.AsSpan(0, separator), NumberStyles.None,
                        CultureInfo.InvariantCulture, out var ms))
                    throw new InvalidOperationException("Incomplete time breakdown for a search trend bucket.");

                counts.Add(bucket.AddMilliseconds(ms), name[(separator + 1)..], (long)field.Value);
            }
        }

        return (counts.Current, counts.Previous);
    }

    private async Task<(DateTime Bucket, SortedSetEntry[] Totals, HashEntry[] Timings)> ReadBucketAsync(
        DateTime bucket, bool partial)
    {
        var key = GetBucketKey(bucket);
        if (!partial)
        {
            var totals = await _database.SortedSetRangeByRankWithScoresAsync(key);
            if (totals.Length > 0) return (bucket, totals, []);
        }

        var fields = await _database.HashGetAllAsync(key + ":times");
        if (partial && fields.Length == 0 && await _database.KeyExistsAsync(key))
            throw new InvalidOperationException("Missing event times for a partial search trend bucket.");

        return (bucket, [], fields);
    }

    private string GetBucketKey(DateTime start) =>
        FormattableString.Invariant($"{_prefix}search-trends:{start:yyyyMMddHHmm}");
}
