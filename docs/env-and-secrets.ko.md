# 로컬 환경 설정과 시크릿

[English](env-and-secrets.md) | 한국어 | [日本語](env-and-secrets.ja.md)

[실행 순서](../README.ko.md) · [데모 계정](../infra/seed/README.ko.md)

## 처음 실행할 때

저장소 루트에서 실행합니다. 스크립트는 없는 파일만 만들며 기존 비밀번호, 서명 키, Azure 연결 정보를 덮어쓰지 않습니다. 아래 두 방법 중 하나를 쓰세요. Windows에서 스크립트 실행이 차단되면 두 번째 명령으로 해당 프로세스에서만 실행할 수 있습니다.

```powershell
./infra/setup-local.ps1
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./infra/setup-local.ps1
```

| 사용하는 곳 | 예시 → 로컬 파일 | 역할 |
| --- | --- | --- |
| Compose | [`.env.example`](../.env.example) → `.env` | 호스트 포트, DB와 Redis 인증, 선택 사항인 OpenAI 키. |
| ASP.NET Core | [`appsettings.example.json`](../backend-dotnet/WebApi/appsettings.example.json) → `backend-dotnet/WebApi/appsettings.json` | 서비스 주소와 최초 설정 시 무작위로 생성한 JWT 서명 키. |
| React | [`.env.example`](../frontend-react/.env.example) → `frontend-react/.env` | `PORT`, `REACT_APP_API_URL` |

루트 `.env`를 호스트의 API나 React가 자동으로 읽지는 않습니다. [Java](../backend-java/README.ko.md)와 [단독 Node.js](../jerrygram-recommend/README.ko.md)는 각자 별도 설정을 사용합니다. Docker의 추천 서비스에는 단독 실행용 파일 대신 Compose가 값을 전달합니다.

## 포트와 연결 설정

브라우저와 호스트 API는 아래 호스트 포트에 연결합니다. 컨테이너끼리는 `redis:6379`, `postgres:5432`, `kafka:29092`처럼 서비스 이름과 내부 포트로 연결합니다.

| 서비스 | 호스트 포트 | 변경할 설정 |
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

- **PostgreSQL / Redis**: `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB`, `REDIS_PASSWORD`를 바꾸면 API의 DB 연결 문자열 또는 `RedisCache:Password`도 맞추세요. 이미 초기화한 PostgreSQL 볼륨의 계정과 암호는 환경 변수를 바꿔도 갱신되지 않습니다.
- **Blob**: `UseDevelopmentStorage=true`는 `127.0.0.1:10000`의 Azurite에 연결합니다. 포트를 바꾸면 변경한 BlobEndpoint를 포함한 전체 연결 문자열이 필요합니다. 기존 에뮬레이터를 사용해도 됩니다. 실제 Azure를 쓸 때는 API 프로세스의 `AzureBlobStorage__ConnectionString`을 설정하세요. 업로더가 공개 읽기 방식으로 컨테이너를 만들기 때문에 게시물 공개 범위가 이미지 URL 접근까지 막지는 않습니다. 민감한 사진은 쓰지 마세요.
- **OpenAI**: `OPENAI_API_KEY`가 비어 있으면 최신 공개 글을 반환합니다. 키를 설정하면 캐시에 없는 캡션 텍스트가 OpenAI에 전달될 수 있습니다. `.env`를 바꾼 뒤 추천 컨테이너를 다시 만드세요. 키가 설정됐다고 해서 외부 호출 성공이 보장되지는 않습니다.

## 상태 확인과 문제 해결

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml config --quiet
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build recommend azurite
Invoke-RestMethod http://localhost:13001/health | Select-Object recommendationMode, cache
```

기본 설정의 예상 결과는 `recent`와 `cache.redisReady = true`입니다. 서버가 응답하더라도 `memory`라면 임베딩에 Redis를 쓰지 않습니다. `REDIS_PASSWORD`와 내부 주소 `redis://redis:6379`를 확인하세요. API 포트를 바꾸더라도 React의 API 주소는 `/api`로 끝나야 합니다.

기본 이벤트 적재는 Logstash가 처리합니다. Kafka Connect 작업자는 실험할 때만 켜세요. 자동으로 등록되는 싱크는 없습니다. 같은 이벤트를 같은 색인에 두 번 적재하면 집계가 부풀 수 있습니다.

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect up -d kafka-connect
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect stop kafka-connect
```

이 구성은 로컬 개발용입니다. 외부에 공개하지 말고 실제 설정 파일은 커밋하지 마세요. `REACT_APP_*` 값, 로그, 스크린샷에는 시크릿을 넣지 않습니다. CI에는 운영 키가 필요하지 않습니다.
