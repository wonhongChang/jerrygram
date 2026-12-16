# ローカル設定とシークレット

[English](env-and-secrets.md) | [한국어](env-and-secrets.ko.md) | 日本語

[起動手順](../README.ja.md) · [デモアカウント](../infra/seed/README.ja.md)

## 初回セットアップ

リポジトリのルートでどちらか一方を実行します。未作成のファイルだけを作り、既存のパスワード、署名キー、Azure の接続設定は変更しません。Windows でスクリプトの実行が制限されている場合は、2番目のコマンドでそのプロセスだけに実行を許可します。

```powershell
./infra/setup-local.ps1
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./infra/setup-local.ps1
```

| 読み込み元 | テンプレート → ローカルファイル | 用途 |
| --- | --- | --- |
| Compose | [`.env.example`](../.env.example) → `.env` | ホスト側のポート、DB と Redis の認証情報、任意の OpenAI キー。 |
| ASP.NET Core | [`appsettings.example.json`](../backend-dotnet/WebApi/appsettings.example.json) → `backend-dotnet/WebApi/appsettings.json` | 接続先と初回作成時にランダムに生成する JWT 署名キー。 |
| React | [`.env.example`](../frontend-react/.env.example) → `frontend-react/.env` | `PORT`, `REACT_APP_API_URL` |

ホストの API と React はルートの `.env` を読み込みません。[Java](../backend-java/README.ja.md) と [単独で起動する Node.js](../jerrygram-recommend/README.ja.md) はそれぞれ専用の設定を使います。Docker の推薦サービスは単独起動用のファイルではなく Compose の設定を使います。

## ポートと接続先

ブラウザーとホストの API では下表のホスト側ポートを使います。コンテナ間では `redis:6379`、`postgres:5432`、`kafka:29092` のようにサービス名と内部ポートを使います。

| サービス | ホスト側 | 変更する設定 |
| --- | ---: | --- |
| React | 13000 | `PORT`, `AllowedOrigins`, `CORS_ORIGINS` |
| ASP.NET Core | 5018 | `--urls`, `REACT_APP_API_URL`, `-ApiBaseUrl` |
| Azurite Blob | 10000 | `JG_AZURITE_BLOB_PORT`, `AzureBlobStorage:ConnectionString` |
| PostgreSQL | 15433 | `JG_POSTGRES_PORT`, `ConnectionStrings:DefaultConnection` |
| Redis | 16380 | `JG_REDIS_PORT`, `ConnectionStrings:Redis` |
| Elasticsearch | 19200 | `JG_ELASTICSEARCH_PORT`, `Elasticsearch:Url` |
| Kafka | 19092 | `JG_KAFKA_PORT`, `Kafka:BootstrapServers`, `SearchTrendStreamProcessor:BootstrapServers` |
| Node.js | 13001 | `JG_RECOMMEND_PORT`, `Recommendation:BaseUrl` |
| Kafka UI / Kibana | 18081 / 15601 | `JG_KAFKA_UI_PORT`, `JG_KIBANA_PORT` |
| Logstash API / Beats | 19600 / 15044 | `JG_LOGSTASH_API_PORT`, `JG_LOGSTASH_BEATS_PORT` |
| Kafka Connect | 18083 | `JG_KAFKA_CONNECT_PORT` (`--profile connect`) |

- **PostgreSQL / Redis**: `POSTGRES_USER`、`POSTGRES_PASSWORD`、`POSTGRES_DB`、`REDIS_PASSWORD` を変更した場合は API の DB 接続文字列や `RedisCache:Password` も合わせます。初期化済みの PostgreSQL ボリュームの認証情報は環境変数だけでは変更できません。
- **Blob**: `UseDevelopmentStorage=true` は `127.0.0.1:10000` の Azurite を指します。ポートを変える場合は BlobEndpoint を含む完全な接続文字列を設定するか、既存のエミュレーターを使います。Azure を使う場合は API プロセスに `AzureBlobStorage__ConnectionString` を設定します。画像は公開読み取りを許可したコンテナに保存されます。投稿の公開範囲では URL からの画像取得を制限できないため、機密性のある画像は使わないでください。
- **OpenAI**: `OPENAI_API_KEY` が空なら新しい公開投稿を返します。キーを設定するとキャッシュにない本文が OpenAI に送られる場合があります。`.env` を変更した後は推薦コンテナを作り直します。キーの設定だけでは外部呼び出しの成功を確認できません。

## 状態の確認とトラブル対応

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml config --quiet
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build recommend azurite
Invoke-RestMethod http://localhost:13001/health | Select-Object recommendationMode, cache
```

標準設定では `recent` と `cache.redisReady = true` が目安です。サーバーが応答しても `memory` なら埋め込みに Redis を使っていません。`REDIS_PASSWORD` と内部アドレス `redis://redis:6379` を確認してください。API のポートを変更する場合も React の接続先の末尾は `/api` にします。

イベントの登録は標準で Logstash が担当します。Kafka Connect は実験時だけ起動します。シンクは自動登録されません。同じインデックスに二重に書き込むと集計値が増える場合があります。

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect up -d kafka-connect
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml --profile connect stop kafka-connect
```

この構成はローカル開発用です。外部に公開せず、ローカル設定はコミットしません。`REACT_APP_*`、ログ、スクリーンショットに機密情報を含めないでください。CI に本番用のキーは不要です。
