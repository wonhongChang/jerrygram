# レコメンドと Kafka

言語: [English](recommendation-and-kafka.md) | [한국어](recommendation-and-kafka.ko.md) | 日本語

探索画面は PostgreSQL のデータを使って**投稿**を、検索画面は Kafka のイベントを使って**検索語**を順位付けします。レコメンドサービスは Kafka のイベントを直接読み取りません。

## 探索画面

`GET /api/explore` を受けた .NET は、ログイン状態と Node.js の応答に応じて次のように投稿を返します。

| 条件 | 結果 |
| --- | --- |
| 未ログイン | .NET が Node.js を呼び出さず、公開投稿をいいねの多い順に返します。 |
| ログイン済みで、OpenAI キーがない、またはいいね履歴にキャプションがない | `GET /recommend?userId={id}` がキャプションのある公開投稿を新しい順に返します。OpenAI は呼び出しません。 |
| ログイン済みで、キーといいね履歴のキャプションがある | Node.js がいいねした投稿のキャプションを連結し、各候補をそのテキストとのコサイン類似度が高い順に並べます。埋め込みがキャッシュにない場合はキャプションのテキストを OpenAI に送信します。 |
| Node.js が空の配列を返す、またはエラーやタイムアウトが発生する | .NET がフォロー中のアカウントを除外し、公開投稿をいいねの多い順に返します。 |

最新の投稿が返った場合は正常な応答として扱い、人気投稿に切り替えません。スコアの計算例とキャッシュ設定は[レコメンド API](../jerrygram-recommend/README.ja.md)を参照してください。

## イベント処理

.NET API がイベントをキューに入れ、バックグラウンド処理が Kafka に送信します。既定の構成では、Logstash が次の 3 つのトピックを読み取り、Elasticsearch の日別インデックスに書き込みます。

| トピック | イベント例 | インデックス |
| --- | --- | --- |
| `post-events` | 投稿の作成・削除、いいね・取り消し、コメント | `jerrygram-events-post-*` |
| `user-events` | 登録、ログイン、プロフィール閲覧、フォロー・解除 | `jerrygram-events-user-*` |
| `search-events` | 検索とオートコンプリートのリクエスト | `jerrygram-events-search-*` |

.NET の `SearchTrendStreamProcessor` は別のコンシューマーグループで `search-events` だけを読み取り、Redis の `jg:search-trends:*` に検索語別の合計と時刻別の回数を記録します。Kafka Connect は任意です。`--profile connect` でワーカーを起動しても、シンクコネクタは自動登録されません。

オートコンプリートも集計するため、画面での 1 回の検索から複数のイベントが発生することがあります。`/api/search/popular` は既定で直近 24 時間の検索回数が多い順に並べます。`/api/search/popular/trending` は直近 6 時間とその前の 6 時間を比較し、検索回数が増えた語だけを増加数の多い順に並べます。応答の `count` は増加数ではなく直近 6 時間の検索回数です。

人気検索語の結果がキャッシュにない場合と、急上昇検索語を取得する場合は、.NET が最初に Redis を読み取ります。結果が空の場合や読み取りに失敗した場合だけ Elasticsearch で集計します。期間の境界と順位の決め方は[ストリーム処理ガイド](stream-processing.ja.md)を参照してください。

## ローカル検証

新しいローカル環境で [Docker スタックと .NET API](../README.ja.md) を起動し、Logstash がトピックを購読するまで待ちます。リポジトリのルートから[シード投入と検証のスクリプト](../infra/seed/README.ja.md)を一度実行します。

```powershell
Invoke-RestMethod 'http://localhost:13001/health'
.\infra\seed\seed-jerrygram.ps1
.\infra\seed\verify-jerrygram-demo.ps1
```

`status`（プロセスの応答状態）、`recommendationMode`（`recent` または `personalized`）、`cache.backend`、`cache.redisReady` を確認します。`healthy` は OpenAI を呼び出したことを意味しません。検証結果の `kafkaTopicOffsets` と `elasticsearchEventIndices`、`popularSearches`、`trendingSearches` を見比べます。末尾オフセットはログ上の位置であり、文書数ではありません。

反映が遅い場合は検証スクリプトだけを再実行してください。シードを再投入すると検索イベントが増えます。索引の更新は非同期です。人気検索語は Redis から取得した場合は最大 1 分間、Elasticsearch で集計した場合は最大 5 分間キャッシュされます。

## 隔離環境での検証: 2026-12-16

OpenAI キーを空にした新しい Docker スタックと .NET API でアカウントを 3 件作成し、シード画像を 3 枚アップロードしました。Azurite から各画像を取得した際の応答はすべて HTTP 200 でした。稼働状態は `recommendationMode: recent`、`cache.redisReady: true` でした。検索 8 回の後、`search-events` の末尾オフセットは 8、Elasticsearch の検索文書は 8 件でした。上位の検索語は `kafka`（3 回）と `realtime`（2 回）でした。

## 過去の画面: 2026-05-10

以下の Kafka UI と Kibana の画面は以前のローカル環境で撮影したものです。画面上の数値は 12 月の検証結果ではありません。

![5 月の Kafka UI トピック](assets/screenshots/kafka-ui-topics.png)

![5 月の Kibana イベントインデックス](assets/screenshots/kibana-indices.png)
