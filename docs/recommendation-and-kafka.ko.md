# 추천과 Kafka

언어: [English](recommendation-and-kafka.md) | 한국어 | [日本語](recommendation-and-kafka.ja.md)

탐색 화면은 PostgreSQL 데이터를 바탕으로 **게시물**의 순위를 매깁니다. 검색 화면은 Kafka 이벤트로 **검색어**의 순위를 매깁니다. 추천 서비스는 Kafka 이벤트를 직접 소비하지 않습니다.

## 탐색 화면

`GET /api/explore` 요청을 받으면 .NET은 로그인 여부와 Node.js 응답에 따라 다음과 같이 게시물을 반환합니다.

| 조건 | 결과 |
| --- | --- |
| 비로그인 | .NET이 Node.js를 호출하지 않고 공개 게시물을 좋아요가 많은 순으로 반환합니다. |
| 로그인했지만 OpenAI 키가 없거나 좋아요를 누른 게시물에 캡션이 없는 경우 | `GET /recommend?userId={id}`가 캡션이 있는 공개 게시물을 최신순으로 반환합니다. OpenAI를 호출하지 않습니다. |
| 로그인했고 키와 좋아요 기록에서 가져온 캡션이 모두 있는 경우 | Node.js가 좋아요를 누른 게시물의 캡션을 하나로 연결하고 각 후보와의 코사인 유사도가 높은 순으로 정렬합니다. 임베딩이 캐시에 없으면 캡션 텍스트를 OpenAI로 보냅니다. |
| Node.js 응답이 비어 있거나 요청 실패 또는 시간 초과가 발생한 경우 | .NET이 사용자가 팔로우하는 계정의 게시물을 제외하고 공개 게시물을 좋아요가 많은 순으로 반환합니다. |

최신 게시물 목록도 정상 응답이므로 이 경우에는 인기 게시물로 대체하지 않습니다. 점수 계산 예시와 캐시 설정은 [추천 API 문서](../jerrygram-recommend/README.ko.md)를 참고하세요.

## 이벤트 처리

.NET API가 이벤트를 큐에 넣으면 백그라운드 작업이 Kafka에 발행합니다. 기본 구성에서는 Logstash가 세 토픽을 모두 읽어 Elasticsearch에 날짜별 인덱스로 저장합니다.

| 토픽 | 이벤트 예시 | 인덱스 |
| --- | --- | --- |
| `post-events` | 게시물 작성·삭제, 좋아요·취소, 댓글 작성 | `jerrygram-events-post-*` |
| `user-events` | 회원 가입, 로그인, 프로필 조회, 팔로우·취소 | `jerrygram-events-user-*` |
| `search-events` | 검색 및 자동 완성 요청 | `jerrygram-events-search-*` |

.NET의 `SearchTrendStreamProcessor`는 별도 컨슈머 그룹에서 `search-events`만 읽습니다. Redis의 `jg:search-trends:*` 키에 검색어별 합계와 시각별 횟수를 기록합니다. Kafka Connect는 선택 사항입니다. `--profile connect`로 워커를 시작해도 싱크 커넥터는 자동으로 등록되지 않습니다.

자동 완성도 집계하므로 화면에서 한 번 검색해도 여러 이벤트가 발생할 수 있습니다. `/api/search/popular`는 기본적으로 최근 24시간의 검색 횟수가 많은 순으로 정렬합니다. `/api/search/popular/trending`은 최근 6시간과 그 직전 6시간을 비교해 검색 횟수가 늘어난 검색어만 증가량이 큰 순으로 정렬합니다. 응답의 `count`는 증가량이 아니라 최근 6시간의 검색 횟수입니다.

인기 검색어 결과가 캐시에 없을 때와 급상승 검색어를 조회할 때는 .NET이 Redis를 먼저 읽습니다. Redis 결과가 비어 있거나 조회에 실패한 경우에만 Elasticsearch에서 집계합니다. 구간 경계와 순위 산정 방식은 [스트림 처리 문서](stream-processing.ko.md)를 참고하세요.

## 로컬 검증

[Docker 스택과 .NET API](../README.ko.md)를 새 로컬 환경에서 실행하고 Logstash가 토픽을 구독할 때까지 기다립니다. 저장소 루트에서 [시드 및 검증 스크립트](../infra/seed/README.ko.md)를 한 번 실행합니다.

```powershell
Invoke-RestMethod 'http://localhost:13001/health'
.\infra\seed\seed-jerrygram.ps1
.\infra\seed\verify-jerrygram-demo.ps1
```

`status`(프로세스 응답 여부), `recommendationMode`(`recent` 또는 `personalized`), `cache.backend`, `cache.redisReady`를 확인합니다. `healthy`가 OpenAI 호출을 의미하지는 않습니다. 검증 결과의 `kafkaTopicOffsets`를 `elasticsearchEventIndices`, `popularSearches`, `trendingSearches`와 비교하세요. 끝 오프셋은 로그의 위치이지 문서 수가 아닙니다.

결과 반영이 늦으면 검증 스크립트만 다시 실행하세요. 시드 스크립트를 반복하면 검색 이벤트가 더 발행됩니다. 색인은 비동기로 진행되며 인기 검색어 결과는 Redis에서 조회한 경우 최대 1분, Elasticsearch에서 집계한 경우 최대 5분간 캐시됩니다.

## 격리 환경 검증: 2026-12-16

OpenAI 키를 비운 상태로 새 Docker 스택과 .NET API에서 계정 3개를 만들고 시드 이미지 3개를 업로드했습니다. Azurite에서 세 이미지를 각각 조회한 결과 모두 HTTP 200이었습니다. 상태 응답은 `recommendationMode: recent`, `cache.redisReady: true`였습니다. 검색 8회 후 `search-events` 끝 오프셋은 8, Elasticsearch 검색 문서 수는 8개였습니다. 상위 검색어는 `kafka`(3회), `realtime`(2회)이었습니다.

## 과거 화면: 2026-05-10

아래 Kafka UI와 Kibana 화면은 이전 로컬 환경에서 캡처했습니다. 화면의 수치는 12월 검증 결과와 다릅니다.

![5월 Kafka UI 토픽](assets/screenshots/kafka-ui-topics.png)

![5월 Kibana 이벤트 인덱스](assets/screenshots/kibana-indices.png)
