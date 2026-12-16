# Jerrygram Java Backend

Language: English | [한국어](README.ko.md) | [日本語](README.ja.md)

This is an alternate Spring Boot 3.2 API, not a drop-in replacement for the ASP.NET Core API used by React. The two implementations share PostgreSQL, but their routes and authentication tokens differ.

## Build and test

Use **JDK 21** and the included Gradle wrapper. Run the commands below from `backend-java/`. No running services or private `.env` file are needed for the build.

- PowerShell: `.\gradlew.bat build`
- Bash: `bash ./gradlew build`

CI runs the same build. It checks the application annotation, visibility values and caption parsing, then starts the Spring context with `.env.example` and a mocked data source to exercise `GET /api/health` via MockMvc. These tests do not verify live storage or full API compatibility.

## Run locally

1. Follow the [root setup](../README.md) to start PostgreSQL (`15433`), Redis (`16380`) and Elasticsearch (`19200`). Start the .NET API once against this database to apply EF Core migrations. Java uses the existing schema and does not create tables.
2. Copy [`.env.example`](.env.example) to `.env` as shown below, or update your existing file. Match the database and Redis credentials to your local services. The [local profile](src/main/resources/application-local.properties) reads this file as Java properties, so use unquoted `KEY=value` lines.
3. Run one of the following command pairs.

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
.\gradlew.bat bootRun --args="--spring.profiles.active=local"
```

```bash
test -f .env || cp .env.example .env
bash ./gradlew bootRun --args="--spring.profiles.active=local"
```

Open [the health endpoint](http://127.0.0.1:8081/api/health) to check that the API responds. This endpoint does not probe its dependencies. [Swagger UI](http://127.0.0.1:8081/swagger-ui/index.html) lists the available routes.

- Uploads require Azurite Blob on port `10000` (`UseDevelopmentStorage=true`) or an Azure connection string. There is no local filesystem fallback.
- Personalized Explore results use the recommendation service on port `13001`.
- The local profile generates a new JWT signing key each time it starts. To keep tokens valid across restarts, set a private random `JWT_SECRET` of at least 32 bytes in `.env`. Keep this file out of version control.

## API paths

| Area | Examples |
| --- | --- |
| Authentication | `POST /api/auth/register`, `POST /api/auth/login` |
| Posts | `GET /api/posts`, `POST /api/posts`, `GET /api/posts/{postId}`, `POST /api/posts/{postId}/like` |
| Discovery | `GET /api/explore`, `GET /api/search?query=coffee`, `GET /api/search/autocomplete?query=co` |
| Users | `GET /api/users/me`, `GET /api/users/{userId}`, `GET /api/users/profile/{username}` |

Under [`src/main/java/com/jerrygram/`](src/main/java/com/jerrygram/), `presentation` contains MVC controllers, `application` holds commands and queries, `domain` defines entities and value objects, and `infrastructure` connects Spring Data JPA, Redis, Elasticsearch, Blob Storage and Spring Security.
