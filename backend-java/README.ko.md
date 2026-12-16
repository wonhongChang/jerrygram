# Jerrygram Java 백엔드

언어: [English](README.md) | 한국어 | [日本語](README.ja.md)

Spring Boot 3.2로 구현한 별도의 API입니다. React가 기본으로 사용하는 ASP.NET Core API와 PostgreSQL을 공유하지만, 일부 경로와 인증 토큰이 달라 그대로 교체할 수는 없습니다.

## 빌드 및 테스트

**JDK 21**과 저장소에 포함된 Gradle 래퍼를 사용합니다. 아래 명령은 모두 `backend-java/`에서 실행합니다. 빌드할 때는 외부 서비스나 개인 `.env` 파일이 필요하지 않습니다.

- PowerShell: `.\gradlew.bat build`
- Bash: `bash ./gradlew build`

CI도 같은 빌드를 실행합니다. 테스트는 애플리케이션 어노테이션, 게시물 공개 범위의 열거형 값, 캡션 파싱을 확인합니다. 또 `.env.example`과 모의 데이터 소스로 Spring 컨텍스트를 띄우고 MockMvc로 `GET /api/health`를 호출합니다. 실제 저장소 연결이나 .NET API와의 전체 호환성은 검증하지 않습니다.

## 로컬 실행

1. [루트 설정 안내](../README.ko.md)에 따라 PostgreSQL(`15433`), Redis(`16380`), Elasticsearch(`19200`)를 시작합니다. 같은 데이터베이스에 .NET API를 한 번 실행해 EF Core 마이그레이션을 적용합니다. Java는 기존 스키마를 사용하며 테이블을 만들지 않습니다.
2. 아래 명령으로 [`.env.example`](.env.example)을 `.env`로 복사하거나 기존 파일을 갱신합니다. 데이터베이스와 Redis의 인증 정보를 로컬 서비스에 맞춥니다. [local 프로필](src/main/resources/application-local.properties)이 이 파일을 Java 프로퍼티로 읽으므로 따옴표 없이 `KEY=value` 형식으로 입력합니다.
3. 사용하는 셸에 맞춰 아래 명령을 실행합니다.

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
.\gradlew.bat bootRun --args="--spring.profiles.active=local"
```

```bash
test -f .env || cp .env.example .env
bash ./gradlew bootRun --args="--spring.profiles.active=local"
```

[상태 확인 엔드포인트](http://127.0.0.1:8081/api/health)에서 API 응답을 확인합니다. 이 경로는 외부 서비스 연결을 검사하지 않습니다. 전체 API 목록은 [Swagger UI](http://127.0.0.1:8081/swagger-ui/index.html)에서 볼 수 있습니다.

- 이미지 업로드에는 포트 `10000`에서 실행 중인 Azurite Blob(`UseDevelopmentStorage=true`)이나 Azure 연결 문자열이 필요합니다. 로컬 파일 시스템에 대신 저장하는 기능은 없습니다.
- 탐색 화면의 맞춤 추천은 포트 `13001`의 추천 서비스를 사용합니다.
- local 프로필은 시작할 때마다 JWT 서명 키를 생성합니다. 재시작 후에도 토큰을 유지하려면 `.env`의 `JWT_SECRET`에 최소 32바이트의 비공개 난수를 설정합니다. 이 파일은 커밋하지 않습니다.

## API 경로

| 영역 | 예시 |
| --- | --- |
| 인증 | `POST /api/auth/register`, `POST /api/auth/login` |
| 게시물 | `GET /api/posts`, `POST /api/posts`, `GET /api/posts/{postId}`, `POST /api/posts/{postId}/like` |
| 탐색 | `GET /api/explore`, `GET /api/search?query=coffee`, `GET /api/search/autocomplete?query=co` |
| 사용자 | `GET /api/users/me`, `GET /api/users/{userId}`, `GET /api/users/profile/{username}` |

[`src/main/java/com/jerrygram/`](src/main/java/com/jerrygram/) 아래에서 `presentation`은 MVC 컨트롤러, `application`은 명령과 쿼리, `domain`은 엔티티와 값 객체를 담당합니다. `infrastructure`는 Spring Data JPA, Redis, Elasticsearch, Blob Storage, Spring Security를 연동합니다.
