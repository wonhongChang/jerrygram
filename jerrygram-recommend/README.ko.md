# Jerrygram 추천 API

언어: [English](README.md) | 한국어 | [日本語](README.ja.md)

이 Node.js 서비스는 로그인한 사용자의 .NET 탐색(Explore) 화면에 게시물을 제공합니다. OpenAI 키가 없어도 실행되며, 이때는 개인화 추천 대신 최근 공개 게시물을 반환합니다.

## API

```http
GET /recommend?userId={userId}&limit=10
GET /health
```

PostgreSQL에 등록된 사용자 ID를 사용합니다. 응답은 JSON 배열입니다. 기본 반환 개수는 `MAX_RECOMMENDATIONS`(10개)이며 최대 50개까지 요청할 수 있습니다. 후보가 없으면 빈 배열을 반환합니다.

## 추천 순위

1. PostgreSQL에서 캡션이 비어 있지 않은 공개 게시물을 최신순으로 최대 `MAX_CANDIDATE_POSTS`개(기본 100개) 조회합니다.
2. `OPENAI_API_KEY`가 비어 있거나 없으면 해당 순서대로 요청한 개수만큼 반환합니다. 사용자의 좋아요 기록을 조회하거나 OpenAI를 호출하지 않으며, 응답에 `score`를 넣지 않습니다.
3. 키가 있으면 사용자가 최근 좋아요를 누른 `MAX_USER_CAPTIONS`개(기본 10개) 게시물 중 캡션이 있는 것만 골라 마침표와 공백으로 연결합니다. 사용할 캡션이 없으면 OpenAI를 호출하지 않고 최근 공개 게시물을 반환합니다.
4. 임베딩이 캐시에 없을 때는 연결한 텍스트와 각 후보의 캡션을 따로 OpenAI(`text-embedding-3-small`)에 보냅니다. 연결한 텍스트와의 코사인 유사도가 높은 순으로 정렬한 뒤 반환 개수를 제한합니다. 동점이면 기존 순서를 유지하고, 개별 후보의 임베딩 생성에 실패하면 해당 후보에 0점을 부여합니다.

2차원 벡터로 예를 들면 사용자 벡터가 `(1, 0)`일 때 A = `(3, 4)`는 `3/5 = 0.6`점, B = `(4, 3)`은 `4/5 = 0.8`점입니다. A가 더 최신 게시물이라도 B가 먼저 나옵니다. 게시물이 받은 좋아요 수는 점수에 가중치로 반영하지 않습니다.

서비스가 갑자기 중단되거나 시간 초과 또는 빈 결과가 발생하면 .NET은 로그인한 사용자가 팔로우하지 않는 계정의 인기 게시물을 반환합니다. 비로그인 사용자의 탐색 요청은 이 서비스를 거치지 않습니다. [연동 문서](../docs/recommendation-and-kafka.ko.md)도 참고하세요.

## 상태와 캐시

`GET http://localhost:13001/health` 응답의 주요 필드 예시입니다.

```json
{
  "status": "healthy",
  "recommendationMode": "recent",
  "cache": { "backend": "redis", "redisEnabled": true, "redisReady": true }
}
```

`healthy`는 프로세스가 응답한다는 의미이며 PostgreSQL이나 OpenAI 연결을 보장하지 않습니다. `recommendationMode`는 키가 있으면 `personalized`, 없으면 `recent`입니다. 키의 유효성이나 특정 응답의 개인화 여부를 나타내지는 않습니다.

- `ENABLE_CACHE=false`는 임베딩 캐시를 끕니다. 캐시가 활성화된 상태에서 `USE_REDIS_CACHE=false`로 설정하면 메모리만 사용합니다.
- Redis를 사용해도 새 임베딩은 메모리에 함께 저장합니다. Redis에 값이 없거나 오류가 발생하면 메모리에서 조회합니다. `redisReady`는 설정 여부가 아닌 실제 클라이언트의 연결 상태입니다. `backend` 값은 `redis`, `memory`, `disabled` 중 하나이며 `CACHE_EXPIRY` 기본값은 3,600초입니다.

## 로컬 실행

호스트 포트 충돌을 피하려면 다음 중 한 가지 방법으로 실행하세요.

- **Compose:** [루트 설정](../README.ko.md)을 따릅니다. 컨테이너 내부 포트는 3001, 기본 호스트 포트는 13001입니다. Compose는 `PGHOST`, `PGPORT`, `PGUSER`, `PGPASSWORD`, `PGDATABASE`, `REDIS_URL=redis://redis:6379`와 별도의 `REDIS_PASSWORD`를 전달하므로 `DATABASE_URL`은 필요하지 않습니다. 선택 사항인 OpenAI 키는 이미지가 아닌 루트 `.env`에 설정합니다.
- **단독 실행:** Node.js 22와 초기화된 Jerrygram 데이터베이스를 사용합니다. 이 디렉터리에 `.env`가 없을 때만 새로 만듭니다. [예시 설정](.env.example)은 `PORT=13001`, PostgreSQL `DATABASE_URL`은 localhost:15433, Redis는 localhost:16380을 사용합니다. 각 비밀번호는 로컬 데이터베이스와 Redis 설정에 맞추세요.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
npm ci
npm test
npm run lint
npm start
```

테스트에서는 실제 PostgreSQL, Redis, OpenAI 대신 테스트용 객체를 사용합니다. 린트 명령은 `node --check`로 JavaScript 문법을 검사합니다.

## 구조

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
