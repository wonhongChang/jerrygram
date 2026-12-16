# Jerrygram · ASP.NET Core

English | [한국어](README.ko.md) | [日本語](README.ja.md)

This is the default API for the [React app](../frontend-react/README.md). It handles accounts, uploads, feeds and search. A background worker also maintains search trends. The Java service is a separate implementation, not a dependency.

## Run from the repository root

Use the .NET 8 SDK and Docker Compose v2. The [local setup](../docs/env-and-secrets.md) creates a missing `WebApi/appsettings.json` from the template and generates a signing key. Keep existing connection strings in sync with Compose.

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

The `http` profile runs in Development, exposes [Swagger](http://localhost:5018/swagger) and applies EF Core migrations at startup. Outside Development, migrations are off by default. Set `Database__ApplyMigrationsOnStartup` explicitly to override that policy. Migrations include a welcome post, not the [three demo accounts](../infra/seed/README.md).

## Follow a request

| Request | Entry point and behavior |
| --- | --- |
| `POST /api/auth/register`, `POST /api/auth/login` | [AuthController](WebApi/Controllers/AuthController.cs) · Issue a JWT for subsequent requests. |
| `POST /api/posts` | [CreatePostCommandHandler](Application/Commands/Posts/CreatePostCommandHandler.cs) · Upload multipart images to Blob storage, save the post, update search and invalidate caches. |
| `GET /api/posts/feed` | [PostRepository](Persistence/Repositories/PostRepository.cs) · Filter by author, visibility and follow relationships. |
| `GET /api/explore` | [GetExplorePostsQueryHandler](Application/Queries/Posts/GetExplorePostsQueryHandler.cs) · Call Node.js for signed-in users or use the popularity fallback. |
| `GET /api/search?query=%23coffee` | [SearchService](Infrastructure/Services/SearchService.cs) · Use PostgreSQL for explicit hashtags and Elasticsearch for text. |
| `GET /api/search/popular`, `GET /api/search/popular/trending` | [PopularSearchService](Infrastructure/Services/PopularSearchService.cs) · Read Redis counts first, then aggregate indexed events if needed. |

[Layers, cache lifetimes and failures](../docs/backend-architecture.md) · [Trending algorithm](../docs/stream-processing.md)

## Build and test

```powershell
dotnet build backend-dotnet/WebApi/WebApi.csproj -c Release
dotnet test backend-dotnet/Domain.Tests/Domain.Tests.csproj -c Release
dotnet test backend-dotnet/Infrastructure.Tests/Infrastructure.Tests.csproj -c Release
```

These tests do not start Docker. They cover domain rules, time boundaries and simulated Elasticsearch responses. For a live check use the [seed and verification scripts](../infra/seed/README.md).
