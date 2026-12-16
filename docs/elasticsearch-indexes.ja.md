# Elasticsearch インデックス一覧

言語: [English](elasticsearch-indexes.md) | [한국어](elasticsearch-indexes.ko.md) | 日本語

既定の .NET API は、コンテンツの検索と、Redis で検索語ランキングを取得できない場合のイベント集計に Elasticsearch を使用します。投稿、アカウント、投稿とタグの関連は PostgreSQL に保存されます。新しいクラスターでは、最初の書き込みまでインデックスが存在しない場合があります。

## リクエスト別の参照先

| リクエスト | 参照先と処理 |
| --- | --- |
| `GET /api/search?query=coffee` | `posts` でキャプションとユーザー名を検索し、`users` で入力した文字列から始まるユーザー名を探します。タグの候補は `tags` から取得します。API が投稿の公開範囲を確認します。通常の検索に失敗しても PostgreSQL で再検索はしません。 |
| `GET /api/search?query=%23coffee` | 先頭が `#` の場合は PostgreSQL でタグに関連付けられた投稿 ID を検索し、該当する投稿を取得します。`tags` インデックスは使いません。URL では `#` を `%23` と記述します。 |
| `GET /api/search/autocomplete?query=%23co` | キャッシュに結果がない場合、ハッシュタグでも通常の入力でも `tags` と `users` から候補を取得します。`posts` は参照せず、結果を 5 分間キャッシュします。 |
| `GET /api/search/popular`、`GET /api/search/popular/trending` | 人気検索語ではまず結果のキャッシュを確認します。新たにランキングを取得する場合、両 API とも Redis を優先します。結果がなければ `jerrygram-events-*` からトピックまたはカテゴリーで検索イベントを選び、`@timestamp` で期間を絞って `searchTerm.keyword` を集計します。 |
| `GET /api/explore` | Elasticsearch は使いません。未ログイン時は PostgreSQL から人気の公開投稿を取得します。ログイン時は推薦結果を優先し、結果がなければフォローしていないアカウントの人気の公開投稿を表示します。 |

ハッシュタグで投稿を検索できるのに入力候補だけが出ない場合は、PostgreSQL のタグの関連付けよりも先に `tags` インデックスと入力候補のキャッシュを確認してください。関連コード：[検索](../backend-dotnet/Infrastructure/Services/SearchService.cs)、[検索語ランキング](../backend-dotnet/Infrastructure/Services/PopularSearchService.cs)、[探索](../backend-dotnet/Application/Queries/Posts/GetExplorePostsQueryHandler.cs)。

## イベントとログの保持

[Logstash](../logstash/config/logstash.conf) は Kafka の `search-events`、`post-events`、`user-events` を読み取り、それぞれ `jerrygram-events-search-*`、`jerrygram-events-post-*`、`jerrygram-events-user-*` に日別で記録します。検索イベントには入力候補のリクエストも含まれます。Redis は[別のコンシューマー](stream-processing.ja.md)が更新します。[Kafka Connect](../docker-compose.kafka-elk-extended.yml) は `--profile connect` で有効にするオプションです。ワーカーを起動しても Elasticsearch のシンクコネクターは自動登録されません。

Logstash はマウントした `logs/` 配下のアプリケーションログも読み取れます。これらのログは Kafka イベントとは別に保存されます。`.kibana*` と `.internal.alerts-*` は Kibana が管理する内部インデックスです。

[インデックスライフサイクル管理 (ILM) のスクリプト](../infra/elasticsearch-ilm-setup.sh) は任意で、Compose は自動実行しません。このスクリプトが設定するテンプレートでは、新しく作成される `jerrygram-events-*` は 30 日、`jerrygram-dotnet-backend-*` は 90 日経過後に削除フェーズに入ります。既定の保持期間を保証するものではなく、`posts`、`users`、`tags` には適用されません。

## 読み取り専用の確認手順

以下の PowerShell コマンドでは、ドキュメントの内容を取得せずにクラスターの状態、インデックスごとの件数、エイリアス、検索フィールドの情報を確認できます。`JG_ELASTICSEARCH_PORT` を変更した場合はポート番号を合わせてください。

```powershell
$es = "http://localhost:19200"
Invoke-RestMethod -Method Get "$es/_cluster/health?filter_path=status,number_of_nodes,unassigned_shards"
Invoke-RestMethod -Method Get "$es/_cat/indices?format=json&h=health,index,docs.count,pri,rep&s=index"
Invoke-RestMethod -Method Get "$es/_cat/aliases?format=json&h=alias,index,is_write_index"
Invoke-RestMethod -Method Get "$es/jerrygram-events-search-*/_field_caps?fields=@timestamp,searchTerm.keyword,kafka_topic,event_category"
```

検索語を集計するには、`searchTerm.keyword` の `aggregatable` が `true` である必要があります。ローカルの単一ノード構成では、レプリカを配置する別のノードがないために `yellow` になることがあります。検索障害と判断する前にレプリカ数 (`rep`) と未割り当てのシャードを確認してください。

## 2026 年 5 月 10 日の記録

あるローカル環境で確認した過去の件数です。現在の件数やシードデータの目標値ではありません。当時のアプリ用インデックスには `posts` が 16 件、`users` が 18 件、`tags` が 9 件ありました。

| 日別インデックス | 2026-05-09 | 2026-05-10 |
| --- | ---: | ---: |
| `jerrygram-events-post-*` | 12 | 5 |
| `jerrygram-events-user-*` | 45 | 12 |
| `jerrygram-events-search-*` | 8 | 8 |

当時は空の `jerrygram-logs-000001` を指すエイリアス `jerrygram-logs` と、過去の .NET および Java のログもありました。いずれも検索機能の動作に必須ではありません。
