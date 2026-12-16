# Jerrygram Java バックエンド

言語: [English](README.md) | [한국어](README.ko.md) | 日本語

Spring Boot 3.2 で実装した別の API です。React が既定で利用する ASP.NET Core API と PostgreSQL を共有しますが、一部のルートや認証トークンが異なるため、そのまま置き換えることはできません。

## ビルドとテスト

**JDK 21** と同梱の Gradle ラッパーを使用します。以下のコマンドはすべて `backend-java/` で実行します。ビルドに外部サービスの起動や個人用の `.env` は必要ありません。

- PowerShell: `.\gradlew.bat build`
- Bash: `bash ./gradlew build`

CI も同じビルドを実行します。テストではアプリケーションのアノテーション、投稿の公開範囲を表す列挙値、キャプションの解析を確認します。また、`.env.example` とモックのデータソースで Spring コンテキストを起動し、MockMvc で `GET /api/health` を呼び出します。実際のストレージへの接続や .NET API との完全な互換性は検証しません。

## ローカル実行

1. [ルートのセットアップ手順](../README.ja.md)に従い、PostgreSQL (`15433`)、Redis (`16380`)、Elasticsearch (`19200`) を起動します。同じデータベースに対して .NET API を一度起動し、EF Core のマイグレーションを適用します。Java は既存のスキーマを使用し、テーブルを作成しません。
2. 下記のコマンドで [`.env.example`](.env.example) を `.env` にコピーするか、既存のファイルを更新します。データベースと Redis の認証情報はローカル環境に合わせてください。[local プロファイル](src/main/resources/application-local.properties)はこのファイルを Java プロパティとして読み込むため、引用符を付けずに `KEY=value` 形式で記述します。
3. 使用するシェルに合わせて、以下のコマンドを実行します。

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
.\gradlew.bat bootRun --args="--spring.profiles.active=local"
```

```bash
test -f .env || cp .env.example .env
bash ./gradlew bootRun --args="--spring.profiles.active=local"
```

[ヘルスチェック](http://127.0.0.1:8081/api/health)で API が応答することを確認します。このエンドポイントは外部サービスへの接続を確認しません。ルートの一覧は [Swagger UI](http://127.0.0.1:8081/swagger-ui/index.html)で確認できます。

- 画像のアップロードには、ポート `10000` で動作する Azurite Blob (`UseDevelopmentStorage=true`) または Azure の接続文字列が必要です。ローカルファイルへの代替保存は行いません。
- 探索画面の個別推薦にはポート `13001` の推薦サービスを使用します。
- local プロファイルでは起動のたびに JWT の署名鍵を生成します。再起動後もトークンを有効にするには、32 バイト以上の秘密の乱数を `.env` の `JWT_SECRET` に設定してください。このファイルはコミットしないでください。

## API のルート

| 機能 | 例 |
| --- | --- |
| 認証 | `POST /api/auth/register`, `POST /api/auth/login` |
| 投稿 | `GET /api/posts`, `POST /api/posts`, `GET /api/posts/{postId}`, `POST /api/posts/{postId}/like` |
| 探索 | `GET /api/explore`, `GET /api/search?query=coffee`, `GET /api/search/autocomplete?query=co` |
| ユーザー | `GET /api/users/me`, `GET /api/users/{userId}`, `GET /api/users/profile/{username}` |

[`src/main/java/com/jerrygram/`](src/main/java/com/jerrygram/) 配下では、`presentation` が MVC コントローラー、`application` がコマンドとクエリ、`domain` がエンティティと値オブジェクトを担当します。`infrastructure` は Spring Data JPA、Redis、Elasticsearch、Blob Storage、Spring Security と連携します。
