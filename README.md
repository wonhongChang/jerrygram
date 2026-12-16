# Jerrygram

Jerrygram is a social app for sharing photos. Follow friends to see their latest posts on **Home**, discover new photographers in **Explore**, and follow a hashtag in **Search** to find more of what caught your eye.

English | [한국어](README.ko.md) | [日本語](README.ja.md)

[![Build and test](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml/badge.svg)](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml)

[Architecture](#architecture) · [Try it locally](#try-it-locally) · [Developer guides](#developer-guides)

![Six photos in Jerrygram Explore: Mount Fuji, strawberry cake, a seaside train, coffee, cherry blossoms and Tokyo Tower.](docs/assets/screenshots/jerrygram-explore.png)

**“Was this near Fuji Station?”** Linus asks under Ada’s photo. She replies that it’s a short walk from the north exit. Bookmark the post to keep the directions in **Profile → Saved**. When you share your own photo, you decide whether everyone or just your followers can see the post.

| A conversation under a photo | Tags and audience for a new post |
| --- | --- |
| ![A conversation under a photo](docs/assets/screenshots/jerrygram-detail.png) | ![Tags and audience for a new post](docs/assets/screenshots/jerrygram-create.png) |

<details>
<summary>See the home feed, profile, search and registration screens</summary>

| Following feed | Profile and saved posts |
| --- | --- |
| ![Following feed](docs/assets/screenshots/jerrygram-feed.png) | ![Profile and saved posts](docs/assets/screenshots/jerrygram-profile.png) |

| Hashtag search and live trends | Create an account |
| --- | --- |
| ![Hashtag search and live trends](docs/assets/screenshots/jerrygram-search.png) | ![Create an account](docs/assets/screenshots/jerrygram-register.png) |

[Reproduce the screenshots and view photo credits](frontend-react/README.md)

</details>

These screenshots show the React app with sample responses. The [local demo](infra/seed/README.md) gives you three accounts and three different posts to try following, liking and saving.

## Architecture

### How a photo reaches Home and Explore

![React calls ASP.NET Core. The API and Node.js recommendation service share PostgreSQL and Redis.](docs/assets/photo-app.svg)

**Azure Blob Storage** holds the photo. **PostgreSQL** stores its URL, caption, audience and the relationships between accounts. Home shows your posts and those from people you follow, newest first. If the feed is empty, it shows public posts instead.

**Explore reaches beyond the accounts you follow.** For signed-in users, Node.js selects up to 100 recent public posts with captions. Personalization compares those captions with the text of posts you recently liked. It does not analyze the images or your bookmarks. Without an OpenAI key or usable text from likes, you get recent posts. If the recommendation request fails or returns nothing, the API shows popular posts from accounts you don’t follow.

### How a search also contributes to trends

![A .NET worker counts Kafka search events in Redis. Logstash indexes the events in Elasticsearch so the API can recalculate the rankings if Redis is unavailable.](docs/assets/search-events.svg)

Search for `#weekend` and the API looks up tagged posts in PostgreSQL. Plain text searches use Elasticsearch. Neither needs to wait for the search rankings to update.

The .NET API also sends a search event to **Kafka**. A worker inside the API keeps running counts in **Redis**. If those counts are empty or unavailable, the API uses the event history that Logstash writes to Elasticsearch. The Search page checks for new rankings every 10 seconds while visible, but processing and caching can delay changes.

## Try it locally

You need Docker Compose v2, the .NET 8 SDK, Node.js 20 or 22 with npm, and PowerShell. Start each terminal at the repository root. The data stores, Kafka, monitoring tools and recommendation service run in Docker. The .NET API and React dev server run on the host. An OpenAI key is optional.

> Only upload photos you can share publicly. Anyone with the image URL may be able to view a photo even if the post is for followers only. With an OpenAI key, the recommendation service may send captions to OpenAI and incur charges.

**1. Start the infrastructure and API**

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

Setup creates missing files only. The HTTP profile applies database migrations in Development. Azurite provides local Blob storage. No cloud account is needed. [Settings and port conflicts](docs/env-and-secrets.md)

**2. Start the web app in a second terminal**

```powershell
cd frontend-react
npm ci
npm start
```

Open [Jerrygram](http://localhost:13000) and create an account, or load the demo below. [Swagger](http://localhost:5018/swagger) is available in Development.

**3. Optional: add demo data in a third terminal**

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

On a fresh local database, sign in as `jerry@example.com` with `Jerrygram123!` after seeding. A name conflict may produce `jerry+seed@example.com`. Check the script output. Rerunning normally submits eight more searches; use `-SkipSearches` to avoid that.

**After signing in**, look for Ada and Linus on Home and a post by Linus under Profile → Saved. Once processing catches up, Search should reflect the seed’s three searches for `kafka` and two for `realtime`. If results lag, rerun just the verification script.

To stop, press Ctrl+C in each server terminal and run the following from the root. Volumes are retained.

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

## Developer guides

| Question | Where to look |
| --- | --- |
| Which posts can I see in my feed? | [React and TypeScript](frontend-react/README.md) · [ASP.NET Core](backend-dotnet/README.md) · [Backend architecture](docs/backend-architecture.md) |
| How does a like influence recommendations? | [Node.js scoring and embeddings](jerrygram-recommend/README.md) · [Recommendations and Kafka](docs/recommendation-and-kafka.md) |
| Why do Popular and Trending differ? | [24-hour totals and six-hour changes](docs/stream-processing.md) · [Elasticsearch indices](docs/elasticsearch-indexes.md) |
| Can I change ports or reload the demo? | [Local settings](docs/env-and-secrets.md) · [Demo data](infra/seed/README.md) |
| Where does Java fit? | [Java 21 and Spring Boot](backend-java/README.md) provide a separate API that shares PostgreSQL. The default setup does not require it. |

[CI](.github/workflows/ci.yml) builds and runs automated tests. Playwright checks the screens with mocked API responses. We checked the services together in separate Docker environments.

<details>
<summary>Upload and search trend checks</summary>

- [Fresh demo run](docs/recommendation-and-kafka.md): all three uploaded photos returned HTTP 200. After eight searches, the Kafka end offset was 8 and Elasticsearch contained eight search events. This run used no OpenAI key and did not measure recommendation quality.
- [Window boundary experiment](docs/stream-processing.md): after fixing double counting and differences in fallback ranking, we added 39 synthetic events in four stages. Redis and Elasticsearch agreed on both counts and rankings for Popular and Trending at each stage.

</details>
