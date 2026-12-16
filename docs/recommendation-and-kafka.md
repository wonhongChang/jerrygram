# Recommendations and Kafka

Language: English | [한국어](recommendation-and-kafka.ko.md) | [日本語](recommendation-and-kafka.ja.md)

Explore ranks **posts** using PostgreSQL data. Search ranks **terms** from Kafka events. The recommendation service does not consume Kafka.

## Explore

For `GET /api/explore`, .NET chooses a path based on the viewer and the response from Node.js:

| Condition | Result |
| --- | --- |
| Anonymous viewer | .NET returns public posts by like count without calling Node.js. |
| Signed in, no OpenAI key or no liked captions | `GET /recommend?userId={id}` returns recent public posts with nonempty captions, newest first. No OpenAI call. |
| Signed in, key configured and liked captions available | Node.js ranks candidates by cosine similarity to the combined liked captions. Cache misses send caption text to OpenAI for embeddings. |
| Node.js returns no posts, fails or times out | .NET ranks public posts by like count, excluding authors the viewer follows. |

The recent-post response is a successful result, so it does not trigger the popularity fallback. See the [recommendation API](../jerrygram-recommend/README.md) for a scoring example and cache settings.

## Event Processing

The .NET API queues events for background publication. By default, Logstash consumes all three Kafka topics and writes daily Elasticsearch indices.

| Topic | Examples | Index |
| --- | --- | --- |
| `post-events` | Create or delete a post, like, unlike, comment | `jerrygram-events-post-*` |
| `user-events` | Register, sign in, view a profile, follow or unfollow | `jerrygram-events-user-*` |
| `search-events` | Search and autocomplete requests | `jerrygram-events-search-*` |

In a separate consumer group, the .NET `SearchTrendStreamProcessor` reads only `search-events`. It updates Redis term totals and timestamp counts under `jg:search-trends:*`. Kafka Connect is optional: `--profile connect` starts a worker but does not register a sink.

Autocomplete counts, so one search in the UI may generate several events. `/api/search/popular` ranks by count over 24 hours by default. `/api/search/popular/trending` ranks only positive increases between the last six hours and the preceding six. Its `count` is the current six-hour count, not the increase.

On a popular-result cache miss, or for each trending request, .NET reads Redis first. It queries Elasticsearch only when the Redis result is empty or the read fails. See [stream processing](stream-processing.md) for exact boundaries, ranking and fallback behavior.

## Verify Locally

Start the [Docker stack and .NET API](../README.md) and wait for Logstash to subscribe. From the repository root, run the [seed and verification scripts](../infra/seed/README.md) once against a fresh local stack:

```powershell
Invoke-RestMethod 'http://localhost:13001/health'
.\infra\seed\seed-jerrygram.ps1
.\infra\seed\verify-jerrygram-demo.ps1
```

Check `status` (process liveness), `recommendationMode` (`recent` or `personalized`), `cache.backend` and `cache.redisReady`. A healthy process does not prove that OpenAI was called. Compare the verifier's `kafkaTopicOffsets` with `elasticsearchEventIndices`, `popularSearches` and `trendingSearches`. An end offset is a position, not a document count.

If results lag, rerun only the verifier. Seeding again publishes more searches. Indexing is asynchronous, and popular results may be cached for one minute from Redis or five minutes from Elasticsearch.

## Isolated Run: 2026-12-16

A fresh Docker stack and .NET API with an empty OpenAI key created three accounts and uploaded three seed images. All three Azurite image requests returned HTTP 200. Health reported `recommendationMode: recent` and `cache.redisReady: true`. Eight searches produced a `search-events` end offset of 8 and eight Elasticsearch search documents. The leading terms were `kafka` (3) and `realtime` (2).

## Historical Screenshots: 2026-05-10

These Kafka UI and Kibana screenshots show an earlier local stack. Their counts are not the December results.

![Kafka UI topics in May](assets/screenshots/kafka-ui-topics.png)

![Kibana event indices in May](assets/screenshots/kibana-indices.png)
