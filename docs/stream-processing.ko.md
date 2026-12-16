# Kafka와 Redis로 집계하는 검색 트렌드

언어: [English](stream-processing.md) | 한국어 | [日本語](stream-processing.ja.md)

.NET 백엔드는 전용 컨슈머 그룹으로 Kafka `search-events`를 읽어 인기 검색어와 급상승 검색어의 집계에 필요한 횟수를 Redis에 저장합니다. Redis 조회 결과가 비어 있거나 조회에 실패하면 `PopularSearchService`가 Elasticsearch에서 집계합니다.

## 흐름

```mermaid
sequenceDiagram
    participant Web as React Search UI
    participant Api as .NET API
    participant Kafka as Kafka search-events
    participant Processor as SearchTrendStreamProcessor
    participant Redis as Redis buckets
    participant ES as Elasticsearch fallback

    Web->>Api: GET /api/search?query=coffee
    Api->>Kafka: publish SearchEvent
    Processor->>Kafka: consume SearchEvent
    Processor->>Redis: increment term total and timestamp count
    Web->>Api: GET /api/search/popular
    opt Popular result cache miss
        Api->>Redis: read rolling window
        opt Empty result or Redis read failure
            Api->>ES: page through search term counts
        end
    end
    Api-->>Web: ranked search terms
```

## 이동 시간 구간과 순위

캐시를 사용하지 않는 요청마다 UTC 기준 종료 시각을 밀리초 단위로 한 번 정하고, Redis와 Elasticsearch 모두에 적용합니다. 이벤트 발생 시각을 기준으로 시작은 포함하고 끝은 제외합니다(`[start, end)`). 집계 구간은 Redis 버킷 경계가 아니라 요청 시각에 따라 이동합니다.

- **인기 검색어**(`/api/search/popular`): 요청한 기간(기본 24시간)의 검색 횟수가 많은 순으로 정렬합니다.
- **급상승 검색어**(`/api/search/popular/trending`): 최근 6시간과 그 직전 6시간을 비교합니다. 검색 기록이 없는 구간은 0회로 보고, 증가량(`현재 횟수 - 이전 횟수`)이 양수인 검색어만 남깁니다. 증가량이 큰 순으로 정렬하고, 같으면 현재 횟수가 많은 순으로 정렬합니다. 응답의 `count`는 증가량이 아니라 현재 구간의 검색 횟수입니다.

예를 들어 UTC 14:37 기준으로 이전 구간은 `[02:37, 08:37)`, 현재 구간은 `[08:37, 14:37)`입니다. `08:36:59.999`에 발생한 이벤트는 이전 구간에만, `08:37:00.000`에 발생한 이벤트는 현재 구간에만 포함합니다. `14:37:00.000`에 발생한 이벤트는 제외합니다.

두 저장소 모두 검색어 앞뒤의 공백을 제거하고 `ToLowerInvariant()`로 소문자로 변환합니다. 빈 검색어는 제외하고 대소문자 구분 없이 횟수를 합산합니다. 두 순위 모두 동점이면 검색어를 `OrdinalIgnoreCase` 기준 오름차순으로 정렬합니다. 정렬 후 `limit`을 적용하고 1부터 연속으로 순위를 매깁니다.

## 어떤 검색을 세는가

한 번의 검색은 사용자 한 명이나 엔터 키 입력 한 번이 아니라 기록된 요청 한 건을 뜻합니다. 일반 검색, 해시태그 검색, 자동완성 요청을 모두 셉니다. `week`에서 입력을 잠깐 멈췄다가 `weekend`를 검색하면 두 단어가 모두 순위에 들어갈 수 있습니다. `coffee`와 `#coffee`도 서로 다른 항목입니다.

[이벤트 생성](../backend-dotnet/WebApi/Controllers/SearchController.cs) · [화면 요청](../frontend-react/src/pages/SearchPage.tsx)

## 재검증: 1밀리초 차이로 1위가 바뀌는 경우

이전에는 Redis에서 경계가 걸친 한 시간을 두 구간에 모두 더했습니다. 대체 집계는 검색량이 많은 후보를 먼저 골라 덜 검색됐어도 더 빠르게 늘어난 단어가 밀렸습니다. 지금은 두 경로의 [시간 구간](../backend-dotnet/Infrastructure/Services/SearchTrendWindow.cs)과 [순위 규칙](../backend-dotnet/Infrastructure/Services/SearchTrendRanking.cs)을 통일했습니다.

2026-12-16 별도 Docker 환경에서 조회 시각을 14:37 UTC로 고정하고 응답 캐시 없이 측정했습니다. 처음에는 커피가 10회에서 11회로 1회, 산책이 2회에서 7회로 5회 늘었습니다. 이후 산책 4건은 경계 1밀리초 전에, 그다음 1건은 정확히 경계에 넣었습니다.

| 누적 입력 | 추가 입력 | 산책 증가분 | 두 저장소의 급상승 1위 |
| ---: | --- | ---: | --- |
| 30 | 처음 상태 | 7 − 2 = +5 | 산책 |
| 34 | 4 × `08:36:59.999` | 7 − 6 = +1 | 커피 (최근 11회 대 7회) |
| 35 | 1 × `08:37:00.000` | 8 − 6 = +2 | 산책 |
| 39 | 24시간 구간 양 끝 안팎에 4건 | 8 − 6 = +2 | 산책 |

두 소비자가 같은 입력을 모두 처리한 뒤 네 시점에서 인기·급상승의 횟수와 순위가 일치했습니다. 이 결과는 별도 연동 실험이며 처리 속도나 실제 클러스터를 검증하는 CI 결과가 아닙니다.

[경계 테스트](../backend-dotnet/Infrastructure.Tests/SearchTrendWindowTests.cs) · [대체 집계 테스트](../backend-dotnet/Infrastructure.Tests/PopularSearchServiceTests.cs) · [로컬 검증](recommendation-and-kafka.ko.md)

## Redis 모델

Lua 스크립트 하나가 UTC 기준 버킷(`BucketMinutes`, 기본 60분)마다 두 키를 갱신합니다. 기본 접두사를 사용하면 다음과 같습니다.

```text
jg:search-trends:yyyyMMddHHmm
jg:search-trends:yyyyMMddHHmm:times
```

버킷 전체가 한 구간에 속하면 정렬 집합(sorted set)에서 검색어별 합계를 읽습니다. 버킷 중간에 시작, 구간 분할 또는 종료 시각이 있으면 합계 대신 `:times` 해시를 읽습니다. 각 필드는 `<버킷 시작 후 경과한 밀리초>:<검색어>` 조합의 검색 횟수입니다. 아직 끝나지 않은 버킷에서도 구간 안의 이벤트만 집계할 수 있습니다. 두 키 모두 마지막 쓰기 후 `RetentionHours + 2`시간이 지나면 만료됩니다.

시각과 검색어의 조합이 다양하면 해시 필드 수가 이벤트 수에 가까워지고 메모리 사용량도 늘어납니다. 경계에서는 해시 전체를 읽습니다. 버킷을 짧게 설정하면 경계마다 읽는 상세 데이터는 줄지만 전체 구간에서 조회하는 키 수는 늘어납니다.

이전 버전에서 만든 버킷도 전체를 집계할 때는 기존 합계를 사용합니다. 일부만 집계해야 하는 버킷에 합계만 있고 시각 정보가 없으면 전체 결과를 Elasticsearch에서 다시 집계합니다. 기존 버킷에 새 이벤트를 기록할 때는 해시에 `legacy` 표시를 남겨 일부 시각 정보만으로 전체 이력을 집계하지 않도록 합니다.

Redis에서 합계 키만 사라졌다면 남은 시각별 기록으로 전체 버킷을 읽고 이후 검색도 그 기록에만 더합니다. 새 검색만 들어 있는 불완전한 합계를 만들지 않습니다. 두 키가 모두 사라지면 검색이 없던 버킷과 구별할 수 없습니다.

## Elasticsearch 대체 집계

필요한 구간마다 `@timestamp`로 검색 이벤트를 필터링하고 `searchTerm.keyword`의 복합 집계(composite aggregation) 결과를 `after_key`로 페이지당 최대 1,000개씩 읽습니다. 모든 검색어를 읽은 후 순위를 매기므로 검색 횟수 상위권 밖의 급상승 검색어도 찾을 수 있습니다. 고유 검색어가 많을수록 요청 횟수와 집계용 메모리 사용량이 늘어납니다. 한 페이지라도 조회에 실패하거나 시간 초과 또는 불완전한 응답이 발생하면 결과 전체를 폐기합니다. 이전 구간 조회 실패를 검색 0회로 처리하지 않습니다.

## 설정

```json
{
  "SearchTrendStreamProcessor": {
    "Enabled": true,
    "BootstrapServers": "localhost:19092",
    "Topic": "search-events",
    "ConsumerGroup": "jerrygram-search-trend-processor",
    "ClientId": "jerrygram-search-trend-processor",
    "AutoOffsetReset": "Earliest",
    "PollTimeoutMs": 1000,
    "RetentionHours": 168,
    "BucketMinutes": 60
  }
}
```

## 운영 참고

- 정상 이벤트는 Redis 갱신 후 Kafka 오프셋을 커밋합니다. 형식이 잘못된 메시지는 건너뛰고 커밋합니다. Redis 쓰기 실패 시 경고를 기록하며, 해당 이벤트의 재처리는 보장하지 않습니다.
- 이벤트와 종료 시각이 같으면 순위도 같습니다. 다만 Kafka 소비 지연, Elasticsearch 색인 지연, 이벤트 누락 또는 중복 처리, 요청 시각 차이로 인해 조회 결과가 달라질 수 있습니다.
- 캐시를 활성화하면 인기 검색어 결과는 Redis에서 조회한 경우 최대 1분, Elasticsearch에서 집계한 경우 최대 5분간 캐시합니다. 이 서비스는 급상승 검색어 결과를 캐시하지 않습니다.
