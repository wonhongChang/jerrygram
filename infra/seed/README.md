# Jerrygram Demo Data

Language: English | [한국어](README.ko.md) | [日本語](README.ja.md)

[seed-jerrygram.ps1](seed-jerrygram.ps1) writes real data through the .NET API. Run it only against a local demo database. The [data file](seed-data.json) contains public demo credentials, and the [images](images/) differ from the mocked [UI screenshots](../../frontend-react/README.md).

## First Run

From the repository root in PowerShell, start Docker Compose and the host API (.NET 8 SDK). If they are already running, skip this step.

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

Setup keeps existing files. The default stack includes Azurite Blob Storage at `127.0.0.1:10000` and does not require an OpenAI key. See [local settings](../../docs/env-and-secrets.md) for overrides.

Once the API listens on `http://localhost:5018`, open a second PowerShell terminal at the repository root:

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

On a fresh database, expect `Users: 3`, `Post definitions: 3` and `Search requests attempted: 8`. These are not counts of new rows or delivered events. EF migrations separately provide `admin` and a welcome post. Starting the API does not create `jerry`.

| Login email | Public post | Activity |
| --- | --- | --- |
| `jerry@example.com` | Blob storage | Follows Ada and Linus, likes Ada's post and saves Linus's post |
| `ada@example.com` | Kafka trends | Follows Jerry and likes Jerry's post |
| `linus@example.com` | Recommendations | No outgoing interactions |

Use the corresponding password from [seed-data.json](seed-data.json) in the [React app](../../frontend-react/README.md). As Jerry, check **Home** and **Profile > Saved**. If registration and login both fail for an existing identity, the script retries with a suffix, for example `jerry_seed` and `jerry+seed@example.com`. Check `seedUser.email` in the verification output. Pass the same `-CollisionSuffix` to both scripts if customized.

## Repeat Runs

A normal run repeats all eight searches as Jerry: `kafka` three times, `realtime` twice, and `blob storage`, `recommendation` and `events` once each. To check existing data **without adding searches**, run:

```powershell
./infra/seed/seed-jerrygram.ps1 -SkipSearches
./infra/seed/verify-jerrygram-demo.ps1
```

- Expect `logged in existing user`, `post exists` and `Search requests attempted: 0`. The script checks current follows, likes and saves before writing missing ones.
- Post matching checks author ID and caption only on the first 200 public posts. Interactions target the first matching caption fragment among seed authors on that page. Check any `skip interaction` messages. Older or edited posts can be duplicated; matching posts do not have their images replaced.
- `-SkipPosts` skips uploads. `-SkipInteractions` skips follows, likes, saves **and searches**. Use both for accounts only.

## Read the Report

[verify-jerrygram-demo.ps1](verify-jerrygram-demo.ps1) logs in as Jerry and prints a JSON snapshot, not a pass/fail test. For delayed results, repeat **verification only**. Use `-OutputPath` to save the report locally.

| Field | What to check |
| --- | --- |
| `recommendService.recommendationMode`, `explore` | Without a key, `recent` lists recent public posts with captions. With a key, `personalized` indicates configuration, not proof of a scored response. The API can fall back to popular posts. `recommendService.cache.backend` identifies the cache, not a cache hit. |
| `popularSearches`, `trendingSearches` | Check 24-hour volume and rising terms after asynchronous processing. Previous activity, cache and timing can affect results. |
| `kafkaTopicOffsets` | Sums of partition end offsets, not retained message counts. `null` means unknown. The script uses Docker and `-KafkaContainer jg-kafka` by default. |
| `elasticsearchEventIndices` | Look for `jerrygram-events-*`. An empty result, an error or `recommendService.status: unavailable` calls for a service check. |

Both scripts accept `-ApiBaseUrl` (default `http://localhost:5018/api`) and `-SeedDataPath`. Verification also accepts `-RecommendHealthUrl` and `-ElasticsearchUrl`.

## Shutdown

Stop the host API with Ctrl+C, then run:

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

Named volumes persist. Neither script removes data or rolls back a partial run. Removing volumes would also erase unrelated data in the same volumes.
