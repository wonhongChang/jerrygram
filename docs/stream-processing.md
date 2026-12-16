# Search trends with Kafka and Redis

Language: English | [한국어](stream-processing.ko.md) | [日本語](stream-processing.ja.md)

The .NET backend consumes Kafka `search-events` in a dedicated consumer group. It maintains Redis counts for popular and trending searches. If Redis returns no results or a read fails, `PopularSearchService` uses Elasticsearch.

## Flow

```mermaid
sequenceDiagram
    participant Web as React Search UI
    participant Api as .NET API
    participant Kafka as Kafka search-events
    participant Processor as SearchTrendStreamProcessor
    participant Redis as Redis buckets
    participant ES as Elasticsearch fallback

    Web->>Api: GET /api/search?query=coffee
    Api->>Kafka: publish SearchEvent
    Processor->>Kafka: consume SearchEvent
    Processor->>Redis: increment term total and timestamp count
    Web->>Api: GET /api/search/popular
    opt Popular result cache miss
        Api->>Redis: read rolling window
        opt Empty result or Redis read failure
            Api->>ES: page through search term counts
        end
    end
    Api-->>Web: ranked search terms
```

## Rolling Windows and Ranking

Each uncached request fixes one UTC end time at millisecond precision for both readers. Windows use event time and include the start but exclude the end: `[start, end)`. They move with the request, not with Redis bucket boundaries.

- **Popular** (`/api/search/popular`): count searches over the requested period (default 24 hours) and sort by count descending.
- **Trending** (`/api/search/popular/trending`): compare the latest six hours with the preceding six. Keep only positive increases (`current - previous`, with missing counts treated as zero). Sort by increase descending, then current count descending. The returned `count` is the current count, not the increase.

At 14:37 UTC, the previous window is `[02:37, 08:37)` and the current window is `[08:37, 14:37)`. An event at `08:36:59.999` belongs only to the previous window; `08:37:00.000` belongs only to the current one. An event at `14:37:00.000` is excluded.

Both readers trim terms, lowercase them with `ToLowerInvariant()`, skip blanks and merge counts case-insensitively. Both rankings break remaining ties by term in ascending `OrdinalIgnoreCase` order, apply `limit`, then assign consecutive ranks starting at 1.

## What a search counts

The unit is a recorded request, not a unique person or an Enter key press. The API publishes general, hashtag and autocomplete requests. All three count. Pausing while typing `week` before submitting `weekend` can put both strings in the ranking. `coffee` and `#coffee` are different terms.

[Event producer](../backend-dotnet/WebApi/Controllers/SearchController.cs) · [Browser requests](../frontend-react/src/pages/SearchPage.tsx)

## Regression: when one millisecond changes the leader

Previously Redis counted the whole hour containing the six-hour boundary twice. The fallback selected frequent terms first, so a less frequent but faster-rising term could lose. Both paths now use the same [window](../backend-dotnet/Infrastructure/Services/SearchTrendWindow.cs) and [ordering rules](../backend-dotnet/Infrastructure/Services/SearchTrendRanking.cs).

Isolated Docker check on 2026-12-16, clock fixed at 14:37 UTC, response cache bypassed. The two initial terms were `커피` (coffee, 10 → 11, +1) and `산책` (walk, 2 → 7, +5). The four additional walk requests arrived one millisecond before the cutoff; the fifth was exactly on it.

| Total events | New input | Walk increase | Trending #1 in both stores |
| ---: | --- | ---: | --- |
| 30 | Initial set | 7 − 2 = +5 | Walk |
| 34 | 4 × `08:36:59.999` | 7 − 6 = +1 | Coffee (11 vs 7) |
| 35 | 1 × `08:37:00.000` | 8 − 6 = +2 | Walk |
| 39 | 4 events around the 24 h endpoints | 8 − 6 = +2 | Walk |

At all four checkpoints, counts and ranks matched after both consumers caught up. This was a controlled integration check, not a latency benchmark or a live-cluster CI test.

[Boundary tests](../backend-dotnet/Infrastructure.Tests/SearchTrendWindowTests.cs) · [Fallback tests](../backend-dotnet/Infrastructure.Tests/PopularSearchServiceTests.cs) · [Local check](recommendation-and-kafka.md)

## Redis Model

One Lua script updates two keys per UTC bucket (`BucketMinutes`, default 60). With the default prefix:

```text
jg:search-trends:yyyyMMddHHmm
jg:search-trends:yyyyMMddHHmm:times
```

For a bucket wholly inside one window, the reader uses the sorted set of term totals. For a bucket crossing the start, split or end, it reads the `:times` hash instead. Each field counts one `<milliseconds since bucket start>:<term>` pair. This keeps the partial current bucket live without counting out-of-window events. Both keys expire `RetentionHours + 2` hours after the last write.

The hash can approach one field per event. Memory use grows with distinct timestamp/term pairs, and a boundary read fetches the entire hash. Smaller buckets reduce the amount of detail read at each boundary but increase the number of keys read per window.

Legacy totals still work for whole buckets. If a partial bucket has totals but no timing detail, the reader falls back to Elasticsearch for the entire result. New writes to an old bucket mark its hash as `legacy` so incomplete detail is never mistaken for a complete history.

If Redis evicts only the totals, the reader uses the surviving timing hash even for a whole bucket. Later writes update that hash without restarting the total from a partial count. If both keys disappear, the bucket is indistinguishable from one with no searches.

## Elasticsearch Fallback

For each required window, Elasticsearch filters search events by `@timestamp` and pages through a composite aggregation on `searchTerm.keyword` using `after_key` (up to 1,000 terms per page). Reading all terms before ranking avoids missing a rising term outside the most frequent terms. More distinct terms mean more requests and more memory for counts. A failed, timed-out or incomplete page invalidates the result; a failed previous window is not treated as zero searches.

## Configuration

```json
{
  "SearchTrendStreamProcessor": {
    "Enabled": true,
    "BootstrapServers": "localhost:19092",
    "Topic": "search-events",
    "ConsumerGroup": "jerrygram-search-trend-processor",
    "ClientId": "jerrygram-search-trend-processor",
    "AutoOffsetReset": "Earliest",
    "PollTimeoutMs": 1000,
    "RetentionHours": 168,
    "BucketMinutes": 60
  }
}
```

## Operational Notes

- The processor commits valid events after updating Redis. It skips and commits malformed messages. A failed Redis write logs a warning; replay of that event is not guaranteed.
- The same events and end time give the same ranking. Kafka consumer lag, Elasticsearch indexing delays, missing or replayed events, and different request times can produce different snapshots.
- With caching enabled, popular results are cached for up to one minute from Redis or five minutes from Elasticsearch. Trending results are not cached by this service.
