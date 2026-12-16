# Jerrygram · ASP.NET Core

[English](README.md) | [한국어](README.ko.md) | 日本語

[React アプリ](../frontend-react/README.ja.md) が標準で使う API です。アカウント、画像のアップロード、フィード、検索を処理し、バックグラウンドで検索語を集計します。Java 版は別実装のため同時に起動する必要はありません。

## リポジトリのルートから起動

.NET 8 SDK と Docker Compose v2 が必要です。[ローカル設定](../docs/env-and-secrets.ja.md) スクリプトは `WebApi/appsettings.json` がない場合だけテンプレートから作成し、署名キーを生成します。既存の設定は Compose の接続先と照合してください。

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

`http` プロファイルは Development で [Swagger](http://localhost:5018/swagger) を有効にし、起動時に EF Core のマイグレーションを実行します。他の環境では自動適用を既定で無効にしています。変更する場合は `Database__ApplyMigrationsOnStartup` を明示します。最初のマイグレーションにはサンプル投稿がありますが、[デモアカウント3件](../infra/seed/README.ja.md) は別途作成します。

## リクエストを追う

| リクエスト | 実装と動作 |
| --- | --- |
| `POST /api/auth/register`, `POST /api/auth/login` | [AuthController](WebApi/Controllers/AuthController.cs) · 以降のリクエストで使う JWT を発行します。 |
| `POST /api/posts` | [CreatePostCommandHandler](Application/Commands/Posts/CreatePostCommandHandler.cs) · 画像のアップロード、投稿の保存、検索インデックスの更新、キャッシュの無効化を行います。 |
| `GET /api/posts/feed` | [PostRepository](Persistence/Repositories/PostRepository.cs) · 投稿者、公開範囲、フォロー関係で絞り込みます。 |
| `GET /api/explore` | [GetExplorePostsQueryHandler](Application/Queries/Posts/GetExplorePostsQueryHandler.cs) · ログイン中は Node.js に推薦を依頼し、結果が空なら人気投稿を返します。 |
| `GET /api/search?query=%23coffee` | [SearchService](Infrastructure/Services/SearchService.cs) · ハッシュタグは PostgreSQL、通常のテキストは Elasticsearch で探します。 |
| `GET /api/search/popular`, `GET /api/search/popular/trending` | [PopularSearchService](Infrastructure/Services/PopularSearchService.cs) · Redis の集計が空または取得できない場合に検索イベントを再集計します。 |

[各層の役割・キャッシュ・障害時の動作](../docs/backend-architecture.ja.md) · [ランキングの計算](../docs/stream-processing.ja.md)

## ビルドとテスト

```powershell
dotnet build backend-dotnet/WebApi/WebApi.csproj -c Release
dotnet test backend-dotnet/Domain.Tests/Domain.Tests.csproj -c Release
dotnet test backend-dotnet/Infrastructure.Tests/Infrastructure.Tests.csproj -c Release
```

テストは Docker を起動せず、ドメインのルール、集計期間の境界、Elasticsearch の模擬応答を確認します。実サービスとの連携には[データ投入と検証スクリプト](../infra/seed/README.ja.md)を使います。
