# Jerrygram

Jerrygram은 사진으로 일상을 나누는 SNS입니다. 친구를 팔로우하면 **Home**에 새 사진이 올라옵니다. **Explore**에서 처음 보는 사람의 사진을 발견하고, **Search**에서 마음에 든 사진의 태그를 따라가 보세요.

[English](README.md) | 한국어 | [日本語](README.ja.md)

[![Build and test](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml/badge.svg)](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml)

[아키텍처](#아키텍처) · [로컬에서 둘러보기](#로컬에서-둘러보기) · [기술 문서](#기술-문서)

![Jerrygram 탐색 화면. 후지산과 딸기 케이크, 해안 열차, 커피, 벚꽃길과 도쿄 타워 사진이 한곳에 모여 있습니다.](docs/assets/screenshots/jerrygram-explore.png)

**“이 사진, 후지역 근처에서 찍었어요?”** Ada가 올린 사진에 Linus가 댓글을 남기자 북쪽 출구에서 조금만 걸으면 된다는 답이 달립니다. 가 보고 싶은 곳은 북마크를 눌러 **프로필 → Saved**에 모아 두세요. 내 사진을 올릴 때는 모두에게 공개할지, 팔로워에게만 보여줄지 선택할 수 있습니다.

| 사진 아래에서 나누는 대화 | 사진에 태그를 달고 공개 범위 정하기 |
| --- | --- |
| ![사진 아래에서 나누는 대화](docs/assets/screenshots/jerrygram-detail.png) | ![사진에 태그를 달고 공개 범위 정하기](docs/assets/screenshots/jerrygram-create.png) |

<details>
<summary>홈 피드, 프로필, 검색, 회원가입 화면 더 보기</summary>

| 팔로우한 사람들의 게시물 | 내 사진과 저장한 글 |
| --- | --- |
| ![팔로우한 사람들의 게시물](docs/assets/screenshots/jerrygram-feed.png) | ![내 사진과 저장한 글](docs/assets/screenshots/jerrygram-profile.png) |

| 태그 검색과 인기 검색어 | 회원가입 |
| --- | --- |
| ![태그 검색과 인기 검색어](docs/assets/screenshots/jerrygram-search.png) | ![회원가입](docs/assets/screenshots/jerrygram-register.png) |

[화면 재현 방법과 사진 출처](frontend-react/README.ko.md)

</details>

위 화면은 실제 React 앱에 예시 데이터를 넣어 촬영했습니다. [로컬 데모](infra/seed/README.ko.md)에서는 계정 세 개와 별도의 게시물 세 건으로 팔로우, 좋아요, 저장을 직접 확인할 수 있습니다.

## 아키텍처

### 사진 한 장이 피드와 탐색에 나오기까지

![React에서 ASP.NET Core를 호출합니다. API와 Node.js 추천 서비스는 PostgreSQL과 Redis를 공유합니다.](docs/assets/photo-app.svg)

사진 파일은 **Azure Blob Storage**에, 사진 주소와 본문, 공개 범위, 팔로우 관계는 **PostgreSQL**에 저장합니다. 홈 피드에는 내 글과 팔로우한 사람의 글이 최신순으로 올라옵니다. 피드가 비어 있으면 다른 사람들의 공개 글을 보여줍니다.

**탐색에서는 아직 팔로우하지 않은 사람의 사진도 볼 수 있습니다.** 로그인하면 Node.js가 본문이 있는 최신 공개 게시물을 최대 100개 가져옵니다. 개인화를 켜면 최근 좋아요를 누른 글과 후보 글의 의미를 비교합니다. 사진 자체나 저장 기록은 비교하지 않습니다. OpenAI 키나 비교할 본문이 없으면 최신순으로 보여줍니다. 추천 요청이 실패하거나 결과가 비면 팔로우하지 않는 계정의 인기 글로 채웁니다.

### 사진을 검색하면 두 가지 일이 일어납니다

![Kafka의 검색 이벤트를 .NET이 Redis에 집계하고 Logstash가 Elasticsearch에 기록합니다. API는 Redis 결과가 없을 때 이벤트를 다시 집계합니다.](docs/assets/search-events.svg)

`#weekend`를 검색하면 PostgreSQL에서 해당 태그가 달린 글을 찾습니다. 일반 본문 검색은 Elasticsearch가 맡습니다. 두 경우 모두 검색어 순위가 갱신되기를 기다리지 않고 결과를 보여줍니다.

검색과 별도로 .NET API가 **Kafka**로 검색 기록을 보내면, 같은 API 안의 작업자가 **Redis**에 미리 집계합니다. Redis 결과가 비었거나 읽기에 실패하면 Logstash가 Elasticsearch에 쌓아 둔 기록을 사용합니다. 검색 화면은 10초마다 순위를 요청하지만 집계와 캐시 때문에 반영은 늦어질 수 있습니다.

## 로컬에서 둘러보기

Docker Compose v2, .NET 8 SDK, Node.js 20 또는 22와 npm, PowerShell이 필요합니다. 각 터미널은 프로젝트 루트에서 시작하세요. 저장소, Kafka, 모니터링 도구와 추천 서비스는 Docker에서, .NET API와 React는 호스트에서 실행합니다. OpenAI 키는 선택 사항입니다.

> 데모에는 공개해도 되는 사진을 사용하세요. 게시물을 팔로워에게만 보여도 이미지 주소 자체는 공개될 수 있습니다. OpenAI 키를 설정하면 추천에 쓰는 글이 OpenAI로 전송되어 비용이 발생할 수 있습니다.

**1. 인프라와 API 시작**

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

설정 스크립트는 없는 파일만 만듭니다. HTTP 프로필로 실행하면 개발 환경에서 데이터베이스 마이그레이션을 적용합니다. 사진은 로컬 Azure Blob 에뮬레이터인 Azurite에 저장하므로 클라우드 계정이 필요 없습니다. [실행 정책, 설정과 포트 충돌](docs/env-and-secrets.ko.md)

**2. 두 번째 터미널에서 웹 실행**

```powershell
cd frontend-react
npm ci
npm start
```

[Jerrygram](http://localhost:13000)에서 직접 가입하거나 아래 데모 계정을 만드세요. 개발 환경에서는 [Swagger](http://localhost:5018/swagger)로 API를 확인할 수 있습니다.

**3. 선택: 세 번째 터미널에서 데모 데이터 추가**

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

새 로컬 DB에 시드를 넣은 뒤 `jerry@example.com` / `Jerrygram123!`로 로그인합니다. 계정 충돌 시 `jerry+seed@example.com`으로 생성될 수 있으니 출력된 계정을 확인하세요. 다시 실행하면 검색 요청이 8건 더 생깁니다. 이를 피하려면 `-SkipSearches`를 붙이세요.

**로그인 후 확인하기:** Home에서 팔로우한 Ada와 Linus의 글을, 프로필의 Saved에서 Linus의 글을 확인하세요. Search에는 집계가 끝나면 시드가 보낸 `kafka` 3회와 `realtime` 2회가 반영됩니다. 늦게 뜬다면 데이터를 다시 넣지 말고 검증 스크립트만 다시 실행하세요.

서버를 실행한 두 터미널에서 Ctrl+C를 누르고 루트에서 아래 명령을 실행하면 데이터를 유지한 채 종료합니다.

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

## 기술 문서

| 궁금한 점 | 관련 문서 |
| --- | --- |
| 피드와 게시물 공개 범위는 어디에서 결정할까? | [React · TypeScript](frontend-react/README.ko.md) · [ASP.NET Core](backend-dotnet/README.ko.md) · [백엔드 구조](docs/backend-architecture.ko.md) |
| 좋아요를 누른 사진은 다음 추천에 어떤 영향을 줄까? | [Node.js 추천 점수와 임베딩](jerrygram-recommend/README.ko.md) · [추천과 Kafka](docs/recommendation-and-kafka.ko.md) |
| 인기 검색어와 급상승 검색어는 왜 다를까? | [24시간 검색량과 6시간 증가량](docs/stream-processing.ko.md) · [Elasticsearch 인덱스](docs/elasticsearch-indexes.ko.md) |
| 포트를 바꾸거나 데모 데이터를 다시 넣으려면? | [환경 설정](docs/env-and-secrets.ko.md) · [데모 데이터](infra/seed/README.ko.md) |
| Java로 구현한 부분은? | [Java 21 · Spring Boot](backend-java/README.ko.md)는 PostgreSQL을 공유하는 별도 API입니다. 기본 실행에는 필요하지 않습니다. |

[CI](.github/workflows/ci.yml)에서는 빌드와 자동 테스트를 실행합니다. Playwright는 모의 API 응답으로 화면을 확인합니다. 실제 서비스 간 연동은 별도 Docker 환경에서 검증했습니다.

<details>
<summary>사진 업로드와 검색어 집계 검증 결과</summary>

- [새 환경에서 실행한 데모](docs/recommendation-and-kafka.ko.md): 올린 사진 세 장이 모두 HTTP 200으로 열렸습니다. 검색 8건을 보낸 뒤 Kafka의 끝 오프셋은 8, Elasticsearch의 검색 이벤트는 8건이었습니다. OpenAI 키 없이 실행했으므로 개인화 품질을 측정한 결과는 아닙니다.
- [검색어 집계 경계 실험](docs/stream-processing.ko.md): 구간 경계의 중복 계산과 대체 집계의 순위 차이를 수정했습니다. 합성 이벤트 39건을 네 단계에 걸쳐 추가했고, 각 단계에서 Redis와 Elasticsearch의 인기·급상승 순위와 횟수가 일치했습니다.

</details>
