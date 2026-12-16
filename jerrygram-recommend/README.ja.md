# Jerrygram レコメンド API

Language: [English](README.md) | [한국어](README.ko.md) | 日本語

この Node.js サービスは、ログイン中のユーザー向けに .NET の探索（Explore）画面に表示する投稿を返します。OpenAI のキーがなくても起動し、その場合は個別のおすすめではなく最新の公開投稿を返します。

## API

```http
GET /recommend?userId={userId}&limit=10
GET /health
```

PostgreSQL に登録済みのユーザー ID を指定します。レスポンスは JSON 配列です。既定の件数は `MAX_RECOMMENDATIONS`（10 件）、上限は 50 件です。候補がない場合は空の配列を返します。

## 順位の決め方

1. PostgreSQL からキャプションが空でない公開投稿を新しい順に最大 `MAX_CANDIDATE_POSTS` 件（既定は 100 件）取得します。
2. `OPENAI_API_KEY` が空または未設定の場合は、この順序で指定件数まで返します。ユーザーのいいね履歴は参照せず、OpenAI を呼び出しません。レスポンスに `score` は含まれません。
3. キーがある場合は、直近のいいね `MAX_USER_CAPTIONS` 件（既定は 10 件）のうち、キャプションがあるものをピリオドと空白で連結します。利用できるキャプションがなければ、OpenAI を呼び出さずに最新の公開投稿を返します。
4. 埋め込みがキャッシュにない場合は、連結したテキストと各候補のキャプションをそれぞれ OpenAI（`text-embedding-3-small`）に送信します。連結したテキストとのコサイン類似度が高い順に並べ、指定件数まで返します。同点の場合は元の順序を維持します。個別の候補の埋め込み生成に失敗した場合、その候補のスコアは 0 になります。

2 次元の例では、ユーザーのベクトルが `(1, 0)` なら、A = `(3, 4)` のスコアは `3/5 = 0.6`、B = `(4, 3)` は `4/5 = 0.8` です。A が新しい投稿でも B が先に表示されます。投稿のいいね総数による重み付けはありません。

サービスが空の配列を返した場合、エラーやタイムアウトが起きた場合は、.NET がログイン中のユーザーがフォローしていないアカウントの人気投稿を返します。未ログインの探索リクエストはこのサービスを経由しません。[連携ガイド](../docs/recommendation-and-kafka.ja.md)も参照してください。

## 稼働状態とキャッシュ

`GET http://localhost:13001/health` のレスポンスの主なフィールドです。

```json
{
  "status": "healthy",
  "recommendationMode": "recent",
  "cache": { "backend": "redis", "redisEnabled": true, "redisReady": true }
}
```

`healthy` はプロセスが応答していることを示します。PostgreSQL や OpenAI との接続確認ではありません。`recommendationMode` はキーが設定済みなら `personalized`、未設定なら `recent` です。キーの有効性や、個々の結果がパーソナライズされたかどうかは示しません。

- `ENABLE_CACHE=false` で埋め込みキャッシュを無効化します。有効な場合でも `USE_REDIS_CACHE=false` にするとメモリだけを使います。
- Redis を使う場合も新しい埋め込みはメモリに保存し、Redis に値がない場合やエラー時にはメモリを参照します。`redisReady` は設定の有無ではなく実際のクライアント接続状態を示します。`backend` の値は `redis`、`memory`、`disabled` のいずれかです。`CACHE_EXPIRY` の既定値は 3,600 秒です。

## ローカル実行

ホストのポートが競合しないよう、どちらか一方を選択してください。

- **Compose:** [ルートの設定手順](../README.ja.md)に従います。コンテナ内のポートは 3001、既定のホストポートは 13001 です。Compose が `PGHOST`、`PGPORT`、`PGUSER`、`PGPASSWORD`、`PGDATABASE`、`REDIS_URL=redis://redis:6379` と別の `REDIS_PASSWORD` を渡すため、`DATABASE_URL` は不要です。任意の OpenAI キーはイメージではなくルートの `.env` に設定します。
- **単独起動:** Node.js 22 と初期化済みの Jerrygram データベースを使います。このディレクトリに `.env` がない場合だけ新規作成してください。[設定例](.env.example)では `PORT=13001`、PostgreSQL の `DATABASE_URL` は localhost:15433、Redis は localhost:16380 を使用します。パスワードはローカルのデータベースと Redis の設定に合わせてください。

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
npm ci
npm test
npm run lint
npm start
```

テストでは PostgreSQL、Redis、OpenAI の代わりにテスト用のオブジェクトを使います。lint コマンドは `node --check` で JavaScript の構文を検査します。

## 構成

```text
jerrygram-recommend/
|- cache/
|  |- embeddingCache.js
|  |- hybridEmbeddingCache.js
|  \- redisEmbeddingCache.js
|- config/
|  |- app.js
|  |- database.js
|  |- openai.js
|  \- redis.js
|- controllers/
|  |- index.js
|  \- recommendController.js
|- middleware/
|  |- cors.js
|  |- errorHandler.js
|  |- logger.js
|  |- monitoring.js
|  \- security.js
|- models/
|  |- Post.js
|  |- RecommendationRequest.js
|  \- ValidationError.js
|- routes/
|  \- index.js
|- scripts/
|  \- check-syntax.js
|- services/
|  |- embeddingService.js
|  |- postRepository.js
|  \- recommendService.js
|- test/
|  |- cache.test.js
|  |- personalized.test.js
|  |- recent.test.js
|  \- recommendation.test.js
|- utils/
|  \- cosine.js
|- validation/
|  \- validators.js
|- .dockerignore
|- .env.example
|- Dockerfile
|- index.js
|- package-lock.json
\- package.json
```
