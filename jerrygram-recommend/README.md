# Jerrygram Recommend API

Language: English | [한국어](README.ko.md) | [日本語](README.ja.md)

The Node.js service supplies posts for signed-in users on the .NET Explore page. It works without an OpenAI key. In that case it returns recent public posts, not personalized recommendations.

## API

```http
GET /recommend?userId={userId}&limit=10
GET /health
```

Use an existing PostgreSQL user ID. The response is a JSON array. The default limit is `MAX_RECOMMENDATIONS` (10); requests are capped at 50. No candidates means an empty array.

## Ranking

1. Fetch up to `MAX_CANDIDATE_POSTS` (100) public posts with nonempty captions from PostgreSQL, newest first.
2. With a blank or missing `OPENAI_API_KEY`, return those posts in that order, up to the limit. The service skips the user's like history, makes no OpenAI calls and omits `score`.
3. With a key, take the last `MAX_USER_CAPTIONS` (10) likes and join the available captions with `. `. If there are no captions, return the same recent posts without calling OpenAI.
4. For uncached embeddings, send the joined text and each candidate caption separately to OpenAI (`text-embedding-3-small`). Sort by descending cosine similarity to the joined text, then apply the limit. Ties keep candidate order. A candidate whose embedding fails gets a score of 0.

Example with two-dimensional vectors: for user vector `(1, 0)`, A = `(3, 4)` scores `3/5 = 0.6` and B = `(4, 3)` scores `4/5 = 0.8`. B ranks first even if A is newer. Like totals are not a ranking weight.

If the service returns no posts, fails or times out, .NET falls back to popular posts from accounts the signed-in user does not follow. Anonymous Explore requests bypass this service. See [the integration guide](../docs/recommendation-and-kafka.md).

## Health and Cache

Example fields from `GET http://localhost:13001/health`:

```json
{
  "status": "healthy",
  "recommendationMode": "recent",
  "cache": { "backend": "redis", "redisEnabled": true, "redisReady": true }
}
```

`healthy` is process liveness, not a PostgreSQL or OpenAI probe. `recommendationMode` reports whether a key is configured (`personalized`) or absent (`recent`); it does not validate the key or describe an individual result.

- `ENABLE_CACHE=false` disables embedding caching. With caching enabled, `USE_REDIS_CACHE=false` selects memory only.
- With Redis enabled, the service keeps a memory copy of new embeddings and uses memory on a Redis miss or error. `redisReady` reflects the client connection, not just configuration. The backend can be `redis`, `memory` or `disabled`. The default `CACHE_EXPIRY` is 3,600 seconds.

## Run Locally

Choose one mode to avoid a host port conflict:

- **Compose:** follow the [root setup](../README.md). The service listens on port 3001 in Docker and publishes port 13001 by default. Compose supplies `PGHOST`, `PGPORT`, `PGUSER`, `PGPASSWORD`, `PGDATABASE`, `REDIS_URL=redis://redis:6379` and a separate `REDIS_PASSWORD`. No `DATABASE_URL` is required. Set the optional OpenAI key in the root `.env`, not in the image.
- **Standalone:** use Node.js 22 and an initialized Jerrygram database. In this directory, create `.env` only if absent. [The sample](.env.example) uses `PORT=13001`, a PostgreSQL `DATABASE_URL` on localhost:15433 and Redis on localhost:16380. Match the local passwords to your database and Redis settings.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
npm ci
npm test
npm run lint
npm start
```

Tests use local doubles for PostgreSQL, Redis and OpenAI. The lint command checks JavaScript syntax with `node --check`.

## Structure

```text
jerrygram-recommend/
|- cache/
|  |- embeddingCache.js
|  |- hybridEmbeddingCache.js
|  \- redisEmbeddingCache.js
|- config/
|  |- app.js
|  |- database.js
|  |- openai.js
|  \- redis.js
|- controllers/
|  |- index.js
|  \- recommendController.js
|- middleware/
|  |- cors.js
|  |- errorHandler.js
|  |- logger.js
|  |- monitoring.js
|  \- security.js
|- models/
|  |- Post.js
|  |- RecommendationRequest.js
|  \- ValidationError.js
|- routes/
|  \- index.js
|- scripts/
|  \- check-syntax.js
|- services/
|  |- embeddingService.js
|  |- postRepository.js
|  \- recommendService.js
|- test/
|  |- cache.test.js
|  |- personalized.test.js
|  |- recent.test.js
|  \- recommendation.test.js
|- utils/
|  \- cosine.js
|- validation/
|  \- validators.js
|- .dockerignore
|- .env.example
|- Dockerfile
|- index.js
|- package-lock.json
\- package.json
```
