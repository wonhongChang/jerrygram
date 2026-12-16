# Jerrygram · ASP.NET Core

[English](README.md) | 한국어 | [日本語](README.ja.md)

[React 웹](../frontend-react/README.ko.md)이 기본으로 사용하는 API입니다. 계정, 이미지 업로드, 피드와 검색을 처리하고 백그라운드에서 검색어 순위를 위한 집계 데이터를 만듭니다. Java 서버는 별도 구현이므로 함께 실행할 필요가 없습니다.

## 저장소 루트에서 실행

.NET 8 SDK와 Docker Compose v2를 사용합니다. [로컬 설정](../docs/env-and-secrets.ko.md) 스크립트는 `WebApi/appsettings.json`이 없을 때 예시 파일로 설정을 만들고 서명 키를 생성합니다. 기존 파일이 있다면 Compose와 연결 정보가 일치하는지 확인하세요.

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

`http` 프로필은 Development 환경에서 [Swagger](http://localhost:5018/swagger)를 열고 시작 시 EF Core 마이그레이션을 적용합니다. 그 외 환경에서는 마이그레이션 자동 적용이 기본적으로 꺼집니다. 필요하면 `Database__ApplyMigrationsOnStartup` 환경 변수로 명시하세요. 초기 마이그레이션에 환영 게시물이 있지만 [데모 계정 3개](../infra/seed/README.ko.md)는 따로 만듭니다.

## 요청 흐름 따라가기

| 요청 | 확인할 코드와 동작 |
| --- | --- |
| `POST /api/auth/register`, `POST /api/auth/login` | [AuthController](WebApi/Controllers/AuthController.cs) · 후속 요청에 사용할 JWT를 발급합니다. |
| `POST /api/posts` | [CreatePostCommandHandler](Application/Commands/Posts/CreatePostCommandHandler.cs) · 이미지 업로드, 게시물 저장, 검색 색인 갱신, 캐시 무효화를 처리합니다. |
| `GET /api/posts/feed` | [PostRepository](Persistence/Repositories/PostRepository.cs) · 작성자, 공개 범위와 팔로우 관계에 따라 글을 고릅니다. |
| `GET /api/explore` | [GetExplorePostsQueryHandler](Application/Queries/Posts/GetExplorePostsQueryHandler.cs) · 로그인 상태에서 Node.js에 추천을 요청하고 결과가 없으면 인기 글로 대체합니다. |
| `GET /api/search?query=%23coffee` | [SearchService](Infrastructure/Services/SearchService.cs) · 명시적인 태그는 PostgreSQL에서, 일반 텍스트는 Elasticsearch에서 찾습니다. |
| `GET /api/search/popular`, `GET /api/search/popular/trending` | [PopularSearchService](Infrastructure/Services/PopularSearchService.cs) · Redis 집계가 비었거나 읽을 수 없을 때 검색 이벤트를 다시 집계합니다. |

[계층별 역할, 캐시와 장애 대응](../docs/backend-architecture.ko.md) · [순위 산정 규칙](../docs/stream-processing.ko.md)

## 빌드와 테스트

```powershell
dotnet build backend-dotnet/WebApi/WebApi.csproj -c Release
dotnet test backend-dotnet/Domain.Tests/Domain.Tests.csproj -c Release
dotnet test backend-dotnet/Infrastructure.Tests/Infrastructure.Tests.csproj -c Release
```

이 테스트는 Docker를 시작하지 않고 도메인 규칙, 시간 경계, 모의 Elasticsearch 응답을 검사합니다. 실제 연동은 [시드와 검증 스크립트](../infra/seed/README.ko.md)를 사용하세요.
