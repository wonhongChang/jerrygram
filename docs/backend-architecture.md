# Jerrygram Backend Architecture

Language: English | [한국어](backend-architecture.ko.md) | [日本語](backend-architecture.ja.md)

React calls the [ASP.NET Core API](../backend-dotnet/README.md) over HTTP. The [Spring Boot API](../backend-java/README.md) is an alternative, not a second step in each request.

![React calls ASP.NET Core. The API and Node.js recommendation service share PostgreSQL and Redis.](assets/photo-app.svg)

Both diagrams show the same ASP.NET Core process. The first follows requests from the browser. The second follows the data, from event publication to a ranking on the Search page. Kafka UI inspects topics; Kibana reads the event indices.

## Where the code lives

| Project | Responsibility |
| --- | --- |
| [WebApi](../backend-dotnet/WebApi/) | Controllers, JWT authentication, validation, middleware and dependency injection |
| [Application](../backend-dotnet/Application/) | Command and query handlers, DTOs, events and interfaces |
| [Domain](../backend-dotnet/Domain/) | Entities and rules such as `PostCaption` and `PostVisibility` |
| [Persistence](../backend-dotnet/Persistence/) | EF Core repositories, PostgreSQL schema and migrations |
| [Infrastructure](../backend-dotnet/Infrastructure/Services/) | Blob, cache, Elasticsearch, Kafka, search rankings and recommendation client |

## Request paths

- **Create a post.** For `POST /api/posts`, the API converts a multipart upload to `UploadFile`. The [handler](../backend-dotnet/Application/Commands/Posts/CreatePostCommandHandler.cs) uploads the image, processes hashtags, saves the post in PostgreSQL, then attempts to index the post and invalidate caches. The controller queues a creation event. Deletion also queues an event; editing does not.
- **Read the feed.** `GET /api/posts/feed` queries PostgreSQL directly. It includes the viewer's own posts at every visibility level and only `Public` or `FollowersOnly` posts from followed accounts. **Private post visibility does not secure a public image URL.** [BlobService](../backend-dotnet/Infrastructure/Services/BlobService.cs) requests public blob access when creating containers.
- **Search.** `GET /api/search?query=coffee` uses Elasticsearch. A leading `#` selects PostgreSQL tag relationships instead. Autocomplete uses Elasticsearch for both forms on cache misses. See the [index guide](elasticsearch-indexes.md).
- **Explore.** `GET /api/explore` returns popular public posts from PostgreSQL to guests. For signed-in users, Node.js ranks captioned public posts by embedding similarity when an OpenAI key and liked captions are available. Otherwise it returns recent candidates without personalization. An empty response, timeout or service failure sends the .NET handler back to popular public posts from accounts the viewer does not follow. See [recommendations](recommendation-and-kafka.md).

Blob operations, database commits, indexing and event delivery are **not one transaction**. An upload failure can stop creation; a later database failure can leave an uploaded image. A failed post index update or removal can leave search results stale after a successful database write.

## Cache behavior

[HybridCacheService](../backend-dotnet/Infrastructure/Services/HybridCacheService.cs) writes to Redis and process memory when enabled. Reads try Redis first, then local memory on a miss or error. A miss in both runs the underlying query. `Cache:UseRedis=false` selects memory only for this cache, not for the separate trend data.

| Cached result | Maximum lifetime |
| --- | --- |
| Public and saved post pages | 15 minutes |
| Post details per viewer | 30 minutes |
| Autocomplete | 5 minutes |
| Nonempty popular searches | 1 minute from Redis rankings, 5 minutes from Elasticsearch |
| Home feed, Explore and trending searches | No result cache in these .NET handlers |

The example settings also expire inactive entries after five minutes. Writes such as likes and edits invalidate related detail and list keys by pattern. Failed invalidation or a different API process's local cache can leave stale entries until expiry.

## Events and rankings

![A .NET worker counts Kafka search events in Redis. Logstash indexes the events in Elasticsearch so the API can recalculate the rankings if Redis is unavailable.](assets/search-events.svg)

[QueuedEventPublisher](../backend-dotnet/Infrastructure/Services/QueuedEventPublisher.cs) buffers up to 1,000 events in memory and drops the oldest when full. A background worker publishes to Kafka. HTTP success does not confirm delivery: shutdown or broker failures can lose events. `Kafka:EnableEventPublishing=false` selects `NoOpEventService` at startup and disables the trend consumer. A broker outage does not switch modes.

- Logstash sends post, user and search events to Elasticsearch. Kafka Connect is optional (`--profile connect`) and does not register a sink automatically.
- When enabled, `SearchTrendStreamProcessor` also consumes `search-events`. Redis sorted sets store per-term bucket totals; companion `:times` hashes let the reader split buckets at millisecond boundaries. Empty rankings or Redis read failures trigger Elasticsearch aggregation. [Search trends](stream-processing.md) explains the two consecutive six-hour windows and delivery limits.

## Startup

[Startup configuration](../backend-dotnet/WebApi/Extensions/ServiceExtensions.cs) applies EF Core migrations by default only in `Development`. `Database:ApplyMigrationsOnStartup` overrides that default. [Demo seeding](../infra/seed/README.md) is separate. See [environment settings](env-and-secrets.md) for local configuration.

<details>
<summary>Diagram sources and earlier designs</summary>

Run `node scripts/render-architecture.mjs` in `frontend-react` after `npm ci`. The [renderer](../frontend-react/scripts/render-architecture.mjs) uses Simple Icons from `react-icons`.

Earlier [system](assets/jerrygram-architecture.png) and [backend](assets/backend-architecture.svg) sketches are for reference only. Their arrows do not describe the current data paths.

</details>
