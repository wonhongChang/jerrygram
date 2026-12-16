# Elasticsearch Index Inventory

Language: English | [한국어](elasticsearch-indexes.ko.md) | [日本語](elasticsearch-indexes.ja.md)

The default .NET API uses Elasticsearch for two different jobs: looking up searchable content and aggregating past events when Redis has no search rankings. PostgreSQL owns the underlying posts, accounts and tag relationships. A new cluster may lack an index until its first write.

## Which requests use which indices?

| Request | Data source |
| --- | --- |
| `GET /api/search?query=coffee` | `posts` matches captions and usernames, `users` matches username prefixes, and `tags` suggests tag names. The API filters posts by visibility. There is no general PostgreSQL retry for this search. |
| `GET /api/search?query=%23coffee` | A leading `#` selects a different path: PostgreSQL looks up post IDs by tag and loads the posts. It does not query the `tags` index. Encode `#` as `%23` in URLs. |
| `GET /api/search/autocomplete?query=%23co` | On a cache miss, both hashtag and plain suggestions query `tags` and `users`, not `posts`. Results are cached for five minutes. |
| `GET /api/search/popular` and `GET /api/search/popular/trending` | Popular searches check the result cache first. For fresh rankings, both endpoints try Redis. If it returns no results, the API aggregates `searchTerm.keyword` across `jerrygram-events-*`, filtering by search topic or category and `@timestamp`. |
| `GET /api/explore` | No Elasticsearch lookup. Guests see popular public posts from PostgreSQL. Signed-in users get recommendations, falling back to popular public posts from accounts they do not follow. |

If a full hashtag search works but suggestions are missing, check the `tags` index and autocomplete cache before investigating the PostgreSQL tag relationships. See [SearchService](../backend-dotnet/Infrastructure/Services/SearchService.cs), [PopularSearchService](../backend-dotnet/Infrastructure/Services/PopularSearchService.cs) and [the Explore handler](../backend-dotnet/Application/Queries/Posts/GetExplorePostsQueryHandler.cs).

## Events, logs and retention

[Logstash](../logstash/config/logstash.conf) consumes Kafka's `search-events`, `post-events` and `user-events` topics and writes daily `jerrygram-events-search-*`, `jerrygram-events-post-*` and `jerrygram-events-user-*` indices. Search events include autocomplete requests. A [separate consumer](stream-processing.md) updates Redis. [Kafka Connect](../docker-compose.kafka-elk-extended.yml) is optional (`--profile connect`); starting its worker does not register an Elasticsearch sink.

Logstash can also read application log files under the mounted `logs/` directory. Those service logs are distinct from Kafka events. Kibana manages `.kibana*` and `.internal.alerts-*` for its own use.

The [index lifecycle management (ILM) script](../infra/elasticsearch-ilm-setup.sh) is optional. Compose does not run it. It installs templates for new `jerrygram-events-*` and `jerrygram-dotnet-backend-*` indices with deletion phases starting at 30 and 90 days respectively. These are not default retention guarantees or policies for `posts`, `users` or `tags`.

## Read-only checks

These PowerShell requests show cluster status, index counts, aliases and search field metadata without retrieving documents. Adjust the host port if you changed `JG_ELASTICSEARCH_PORT`.

```powershell
$es = "http://localhost:19200"
Invoke-RestMethod -Method Get "$es/_cluster/health?filter_path=status,number_of_nodes,unassigned_shards"
Invoke-RestMethod -Method Get "$es/_cat/indices?format=json&h=health,index,docs.count,pri,rep&s=index"
Invoke-RestMethod -Method Get "$es/_cat/aliases?format=json&h=alias,index,is_write_index"
Invoke-RestMethod -Method Get "$es/jerrygram-events-search-*/_field_caps?fields=@timestamp,searchTerm.keyword,kafka_topic,event_category"
```

For the fallback, check that `searchTerm.keyword` is aggregatable. In the local single-node stack, `yellow` can mean a replica has no second node to run on. Check the replica count (`rep`) and unassigned shards before drawing conclusions about search availability.

## Historical snapshot: 2026-05-10

This was one local observation, not a live count or seed-data target. The application indices held `posts`: 16, `users`: 18 and `tags`: 9 documents.

| Daily index | 2026-05-09 | 2026-05-10 |
| --- | ---: | ---: |
| `jerrygram-events-post-*` | 12 | 5 |
| `jerrygram-events-user-*` | 45 | 12 |
| `jerrygram-events-search-*` | 8 | 8 |

That cluster also had a `jerrygram-logs` alias pointing at an empty `jerrygram-logs-000001` index, plus older .NET and Java logs. Their presence is not a requirement for search.
