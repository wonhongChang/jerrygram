# Jerrygram 백엔드 아키텍처

언어: [English](backend-architecture.md) | 한국어 | [日本語](backend-architecture.ja.md)

React는 HTTP로 [ASP.NET Core API](../backend-dotnet/README.ko.md)를 호출합니다. [Spring Boot API](../backend-java/README.ko.md)는 별도의 대체 구현으로, 같은 요청을 이어서 처리하지 않습니다.

![React에서 ASP.NET Core를 호출합니다. API와 Node.js 추천 서비스는 PostgreSQL과 Redis를 공유합니다.](assets/photo-app.svg)

두 그림의 .NET API와 집계 작업자는 한 프로세스에서 실행됩니다. 첫 그림의 화살표는 서비스 호출을, 두 번째 그림의 화살표는 이벤트가 검색어 순위로 바뀌는 과정을 나타냅니다. Kafka UI에서는 토픽을, Kibana에서는 색인된 이벤트를 확인합니다.

## 프로젝트별 역할

| 프로젝트 | 담당 기능 |
| --- | --- |
| [WebApi](../backend-dotnet/WebApi/) | 컨트롤러, JWT 인증, 요청 검증, 미들웨어, 의존성 주입 |
| [Application](../backend-dotnet/Application/) | 명령과 쿼리 처리, DTO, 이벤트, 인터페이스 |
| [Domain](../backend-dotnet/Domain/) | 엔티티와 `PostCaption`, `PostVisibility` 등 도메인 규칙 |
| [Persistence](../backend-dotnet/Persistence/) | EF Core 리포지토리, PostgreSQL 스키마와 마이그레이션 |
| [Infrastructure](../backend-dotnet/Infrastructure/Services/) | Blob, 캐시, Elasticsearch, Kafka, 검색어 순위 집계, 추천 서비스 연동 |

## 요청 처리 흐름

- **게시물 작성.** `POST /api/posts`는 멀티파트 요청의 파일을 `UploadFile`로 변환합니다. [작성 핸들러](../backend-dotnet/Application/Commands/Posts/CreatePostCommandHandler.cs)는 이미지를 업로드하고 해시태그를 처리한 뒤 PostgreSQL에 게시물을 저장합니다. 이어서 게시물 색인과 캐시 무효화를 시도하고, 컨트롤러가 작성 이벤트를 큐에 넣습니다. 삭제할 때도 이벤트를 넣지만 수정할 때는 넣지 않습니다.
- **홈 피드.** `GET /api/posts/feed`는 PostgreSQL을 직접 조회합니다. 내 게시물은 공개 범위와 관계없이, 팔로우한 계정의 게시물은 `Public`과 `FollowersOnly`만 보여 줍니다. **게시물을 비공개로 설정해도 공개 이미지 URL까지 보호되지는 않습니다.** [BlobService](../backend-dotnet/Infrastructure/Services/BlobService.cs)는 컨테이너를 만들 때 개별 Blob의 공개 읽기를 요청합니다.
- **검색.** `GET /api/search?query=coffee`는 Elasticsearch를 사용합니다. 검색어가 `#`으로 시작하면 대신 PostgreSQL에서 태그와 게시물의 연결 정보를 조회합니다. 자동 완성은 두 경우 모두 캐시에 결과가 없으면 Elasticsearch를 사용합니다. [인덱스 안내](elasticsearch-indexes.ko.md)를 참고하세요.
- **탐색.** `GET /api/explore`는 비로그인 사용자에게 PostgreSQL의 인기 공개 게시물을 보여 줍니다. 로그인한 경우 Node.js 서비스는 OpenAI 키와 사용자가 좋아요를 누른 게시물의 캡션이 있으면 임베딩 유사도로 캡션이 있는 공개 게시물의 순위를 매깁니다. 둘 중 하나라도 없으면 개인화하지 않고 최신순으로 반환합니다. 결과가 비어 있거나 시간 초과 또는 오류가 발생하면 .NET이 팔로우하지 않는 계정의 인기 공개 게시물을 조회합니다. [추천 방식](recommendation-and-kafka.ko.md)을 참고하세요.

Blob 작업, 데이터베이스 저장, 색인, 이벤트 전달은 **하나의 트랜잭션이 아닙니다**. 이미지 업로드가 실패하면 작성이 중단될 수 있고, 업로드 후 데이터베이스 저장이 실패하면 이미지가 남을 수 있습니다. 데이터베이스 저장에 성공해도 게시물 색인 갱신이나 삭제가 실패하면 검색 결과에 이전 정보가 표시될 수 있습니다.

## 캐시 동작

[HybridCacheService](../backend-dotnet/Infrastructure/Services/HybridCacheService.cs)는 캐시와 Redis가 활성화되어 있으면 Redis와 프로세스 메모리 양쪽에 결과를 저장합니다. 조회할 때는 Redis를 먼저 확인하고, 값이 없거나 오류가 나면 로컬 메모리를 확인합니다. 두 곳 모두에 없으면 원래 쿼리를 실행합니다. `Cache:UseRedis=false`는 이 캐시만 메모리 전용으로 바꾸며 별도의 검색어 순위 저장소에는 영향을 주지 않습니다.

| 캐시 대상 | 최대 보관 시간 |
| --- | --- |
| 공개 게시물과 저장한 게시물 목록 | 15분 |
| 조회 사용자별 게시물 상세 | 30분 |
| 자동 완성 | 5분 |
| 결과가 있는 인기 검색어 | Redis 집계 결과 1분, Elasticsearch 집계 결과 5분 |
| 홈 피드, 탐색, 급상승 검색어 | .NET 처리 단계에서 결과를 캐시하지 않음 |

예시 설정에서는 5분간 조회되지 않은 항목도 만료됩니다. 좋아요나 게시물 수정 시 관련 상세·목록 캐시를 키 패턴으로 무효화합니다. 무효화에 실패하거나 다른 API 프로세스의 메모리에 값이 남아 있으면 만료 전까지 이전 결과가 보일 수 있습니다.

## 이벤트와 검색어 순위

![Kafka의 검색 이벤트를 .NET이 Redis에 집계하고 Logstash가 Elasticsearch에 기록합니다. API는 Redis 결과가 없을 때 이벤트를 다시 집계합니다.](assets/search-events.svg)

[QueuedEventPublisher](../backend-dotnet/Infrastructure/Services/QueuedEventPublisher.cs)는 이벤트를 메모리에 최대 1,000개 보관하고 큐가 가득 차면 가장 오래된 이벤트를 버립니다. 백그라운드 작업자가 Kafka에 발행합니다. HTTP 요청이 성공해도 프로세스 종료나 브로커 장애로 이벤트가 유실될 수 있습니다. 시작할 때 `Kafka:EnableEventPublishing=false`이면 `NoOpEventService`가 실제 발행을 생략하고 검색어 순위 소비자도 실행하지 않습니다. 브로커 장애로 이 모드가 자동 선택되지는 않습니다.

- Logstash는 게시물·사용자·검색 이벤트를 Elasticsearch에 기록합니다. Kafka Connect는 선택 사항(`--profile connect`)이며 싱크 커넥터를 자동으로 등록하지 않습니다.
- 활성화된 `SearchTrendStreamProcessor`도 `search-events`를 읽습니다. Redis 정렬 집합에는 시간 구간별 검색어 합계를, `:times` 해시에는 구간을 밀리초 단위로 나눠 집계할 때 필요한 정보를 저장합니다. 순위가 비어 있거나 Redis 조회가 실패하면 Elasticsearch에서 집계합니다. 연속된 두 6시간 구간의 비교 방식과 이벤트 전달의 한계는 [검색어 순위 처리](stream-processing.ko.md)를 참고하세요.

## 시작 설정

[시작 코드](../backend-dotnet/WebApi/Extensions/ServiceExtensions.cs)는 기본적으로 `Development`에서만 EF Core 마이그레이션을 적용합니다. `Database:ApplyMigrationsOnStartup`을 지정하면 해당 값이 우선합니다. [데모 데이터 입력](../infra/seed/README.ko.md)은 별도 작업입니다. 로컬 설정은 [환경 설정 안내](env-and-secrets.ko.md)를 참고하세요.

<details>
<summary>구조도 원본과 이전 자료</summary>

`frontend-react`에서 `npm ci`를 마친 뒤 `node scripts/render-architecture.mjs`를 실행하면 두 그림을 다시 만들 수 있습니다. [생성 스크립트](../frontend-react/scripts/render-architecture.mjs)는 `react-icons`의 Simple Icons를 사용합니다.

이전 [전체 구조도](assets/jerrygram-architecture.png)와 [백엔드 개념도](assets/backend-architecture.svg)는 참고용입니다. 일부 화살표가 현재 구현과 다릅니다.

</details>
