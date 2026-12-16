# Local settings and secrets

English | [한국어](env-and-secrets.ko.md) | [日本語](env-and-secrets.ja.md)

[Quick start](../README.md) · [Seed users](../infra/seed/README.md)

## First run

Run from the repository root. The script creates only missing files; it never updates an existing password, signing key or Azure connection. If Windows blocks scripts, the second command runs the same script for this process only. Choose one.

```powershell
./infra/setup-local.ps1
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./infra/setup-local.ps1
```

| Reader | Template → local file | Purpose |
| --- | --- | --- |
| Compose | [`.env.example`](../.env.example) → `.env` | Host ports, database and Redis credentials, optional OpenAI key. |
| ASP.NET Core | [`appsettings.example.json`](../backend-dotnet/WebApi/appsettings.example.json) → `backend-dotnet/WebApi/appsettings.json` | Service endpoints and a new random JWT signing key on first setup. |
| React | [`.env.example`](../frontend-react/.env.example) → `frontend-react/.env` | `PORT`, `REACT_APP_API_URL` |

The root `.env` is not loaded by the host API or React. [Java](../backend-java/README.md) and [standalone Node.js](../jerrygram-recommend/README.md) have their own optional files. The Docker recommendation service reads Compose variables, not the standalone file.

## Ports and connections

Use host ports from the browser or host API. Containers use Compose service names and internal ports, for example `redis:6379`, `postgres:5432` and `kafka:29092`.

| Service | Host port | Setting to change |
| --- | ---: | --- |
| React | 13000 | `PORT`, `AllowedOrigins`, `CORS_ORIGINS` |
| ASP.NET Core | 5018 | `--urls`, `REACT_APP_API_URL`, `-ApiBaseUrl` |
| Azurite Blob | 10000 | `JG_AZURITE_BLOB_PORT`, `AzureBlobStorage:ConnectionString` |
| PostgreSQL | 15433 | `JG_POSTGRES_PORT`, `ConnectionStrings:DefaultConnection` |
| Redis | 16380 | `JG_REDIS_PORT`, `ConnectionStrings:Redis` |
| Elasticsearch | 19200 | `JG_ELASTICSEARCH_PORT`, `Elasticsearch:Url` |
| Kafka | 19092 | `JG_KAFKA_PORT`, `Kafka:BootstrapServers`, `SearchTrendStreamProcessor:BootstrapServers` |
| Node.js | 13001 | `JG_RECOMMEND_PORT`, `Recommendation:BaseUrl` |
| Kafka UI / Kibana | 18081 / 15601 | `JG_KAFKA_UI_PORT`, `JG_KIBANA_PORT` |
| Logstash API / Beats | 19600 / 15044 | `JG_LOGSTASH_API_PORT`, `JG_LOGSTASH_BEATS_PORT` |
| Kafka Connect | 18083 | `JG_KAFKA_CONNECT_PORT` (`--profile connect`) |

- **PostgreSQL / Redis**: If you change `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` or `REDIS_PASSWORD`, also update the API connection string or `RedisCache:Password`. PostgreSQL initialization variables do not reset an existing volume's credentials.
- **Blob**: `UseDevelopmentStorage=true` targets Azurite on `127.0.0.1:10000`. If that port is taken, use a full storage connection string with the matching BlobEndpoint, or use the existing emulator instead. For Azure, set `AzureBlobStorage__ConnectionString` in the API process. The uploader creates containers with public blob reads; post visibility is not file access control. Use non-sensitive photos.
- **OpenAI**: Leave `OPENAI_API_KEY` empty for recent posts. Setting it lets Node send caption text to OpenAI on a cache miss. Recreate the service after editing `.env`. A configured key is not proof that an external call succeeded.

## Check and troubleshoot

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml config --quiet
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build recommend azurite
Invoke-RestMethod http://localhost:13001/health | Select-Object recommendationMode, cache
```

With the template settings, expect `recent` and `cache.redisReady = true`. A running service with `memory` is not using Redis for embeddings. Check `REDIS_PASSWORD` and the internal address `redis://redis:6379`. If you use a different host port for the API, React's URL must still end in `/api`.

Logstash already writes events. Start a Kafka Connect worker only for experiments; it does not register a sink. Sending the same events twice to the same index can inflate counts.

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect up -d kafka-connect
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect stop kafka-connect
```

This stack is for local development. Keep it off public networks. Do not commit local files or put secrets in `REACT_APP_*`, logs or screenshots. CI does not require production keys.
