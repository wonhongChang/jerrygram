# Elasticsearch 인덱스 목록

언어: [English](elasticsearch-indexes.md) | 한국어 | [日本語](elasticsearch-indexes.ja.md)

기본 .NET API는 검색 대상 문서를 찾을 때와 Redis에서 검색어 순위를 얻지 못해 과거 이벤트를 집계할 때 Elasticsearch를 사용합니다. 게시물, 계정, 게시물과 태그의 연결 정보는 PostgreSQL에 저장합니다. 새 클러스터에서는 첫 문서가 기록되기 전까지 해당 인덱스가 없을 수 있습니다.

## 요청별 데이터 출처

| 요청 | 조회 방식 |
| --- | --- |
| `GET /api/search?query=coffee` | `posts`에서 캡션과 사용자 이름을 검색하고, `users`에서 입력값으로 시작하는 사용자 이름을 찾습니다. 태그 후보는 `tags`에서 가져옵니다. API가 게시물 공개 범위를 확인하며, 일반 검색이 실패해도 PostgreSQL에서 재검색하지 않습니다. |
| `GET /api/search?query=%23coffee` | 검색어가 `#`으로 시작하면 PostgreSQL에서 태그에 연결된 게시물 ID를 찾고 해당 게시물을 불러옵니다. `tags` 인덱스는 조회하지 않습니다. URL에서는 `#`을 `%23`으로 표기합니다. |
| `GET /api/search/autocomplete?query=%23co` | 캐시에 결과가 없으면 해시태그와 일반 검색어 모두 `tags`와 `users`에서 후보를 찾습니다. `posts`는 조회하지 않으며 결과는 5분간 캐시합니다. |
| `GET /api/search/popular`, `GET /api/search/popular/trending` | 인기 검색어는 캐시부터 확인합니다. 새 순위가 필요하면 두 API 모두 Redis를 먼저 조회합니다. 결과가 없으면 `jerrygram-events-*`에서 토픽 또는 카테고리로 검색 이벤트를 고르고 `@timestamp`로 기간을 제한해 `searchTerm.keyword`를 집계합니다. |
| `GET /api/explore` | Elasticsearch를 사용하지 않습니다. 비로그인 사용자에게는 PostgreSQL에서 인기 공개 게시물을 가져옵니다. 로그인 사용자에게는 추천 결과를 먼저 보여 주고, 추천이 없으면 팔로우하지 않는 계정의 인기 공개 게시물을 보여 줍니다. |

해시태그 검색은 되는데 자동 완성만 비어 있다면 PostgreSQL의 태그 연결 정보보다 `tags` 인덱스와 자동 완성 캐시를 먼저 확인하세요. 관련 코드: [검색](../backend-dotnet/Infrastructure/Services/SearchService.cs), [검색어 순위](../backend-dotnet/Infrastructure/Services/PopularSearchService.cs), [탐색](../backend-dotnet/Application/Queries/Posts/GetExplorePostsQueryHandler.cs).

## 이벤트와 로그 보관

[Logstash](../logstash/config/logstash.conf)는 Kafka의 `search-events`, `post-events`, `user-events` 토픽을 읽어 각각 `jerrygram-events-search-*`, `jerrygram-events-post-*`, `jerrygram-events-user-*` 인덱스에 날짜별로 기록합니다. 검색 이벤트에는 자동 완성 요청도 포함됩니다. Redis는 [별도 소비자](stream-processing.ko.md)가 갱신합니다. [Kafka Connect](../docker-compose.kafka-elk-extended.yml)는 `--profile connect`로 선택해서 실행하며, 워커를 시작해도 Elasticsearch 싱크 커넥터가 자동 등록되지는 않습니다.

Logstash는 마운트한 `logs/` 디렉터리의 애플리케이션 로그 파일도 읽을 수 있습니다. 이 로그는 Kafka 이벤트와 별도로 저장됩니다. `.kibana*`와 `.internal.alerts-*`는 Kibana가 관리하는 내부 인덱스입니다.

[인덱스 수명 주기 관리(ILM) 스크립트](../infra/elasticsearch-ilm-setup.sh)는 선택 사항이며 Compose에서 자동으로 실행하지 않습니다. 스크립트가 설치하는 템플릿은 새로 생성되는 `jerrygram-events-*`에는 30일, `jerrygram-dotnet-backend-*`에는 90일이 지나면 삭제 단계에 들어가는 정책을 적용합니다. 기본 보관 기간을 보장하는 값이 아니며 `posts`, `users`, `tags`에는 적용되지 않습니다.

## 읽기 전용 확인

다음 PowerShell 명령은 문서 내용을 가져오지 않고 클러스터 상태, 인덱스별 문서 수, 별칭, 검색 필드 정보를 확인합니다. `JG_ELASTICSEARCH_PORT`를 변경했다면 포트를 맞춰 주세요.

```powershell
$es = "http://localhost:19200"
Invoke-RestMethod -Method Get "$es/_cluster/health?filter_path=status,number_of_nodes,unassigned_shards"
Invoke-RestMethod -Method Get "$es/_cat/indices?format=json&h=health,index,docs.count,pri,rep&s=index"
Invoke-RestMethod -Method Get "$es/_cat/aliases?format=json&h=alias,index,is_write_index"
Invoke-RestMethod -Method Get "$es/jerrygram-events-search-*/_field_caps?fields=@timestamp,searchTerm.keyword,kafka_topic,event_category"
```

검색어 순위 집계에 사용하는 `searchTerm.keyword`의 `aggregatable` 값이 `true`인지 확인하세요. 로컬 단일 노드 구성에서는 복제본을 배치할 다른 노드가 없어 `yellow`가 표시될 수 있습니다. 검색 장애로 판단하기 전에 복제본 수(`rep`)와 할당되지 않은 샤드를 확인하세요.

## 2026년 5월 10일 관측 기록

한 로컬 환경에서 확인한 과거 수치입니다. 현재 문서 수나 시드 데이터의 목표 건수가 아닙니다. 당시 앱 인덱스에는 `posts` 16건, `users` 18건, `tags` 9건이 있었습니다.

| 일별 인덱스 | 2026-05-09 | 2026-05-10 |
| --- | ---: | ---: |
| `jerrygram-events-post-*` | 12 | 5 |
| `jerrygram-events-user-*` | 45 | 12 |
| `jerrygram-events-search-*` | 8 | 8 |

당시에는 빈 `jerrygram-logs-000001` 인덱스를 가리키는 `jerrygram-logs` 별칭과 과거 .NET 및 Java 로그도 있었습니다. 검색 기능이 동작하는 데 필요한 항목은 아닙니다.
