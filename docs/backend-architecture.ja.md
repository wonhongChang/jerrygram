# Jerrygram バックエンドの構成

言語: [English](backend-architecture.md) | [한국어](backend-architecture.ko.md) | 日本語

React は HTTP で [ASP.NET Core API](../backend-dotnet/README.ja.md) を呼び出します。[Spring Boot API](../backend-java/README.ja.md) は別の実装であり、同じリクエストを続けて処理するわけではありません。

![React が ASP.NET Core を呼び出し、API と Node.js の推薦サービスが PostgreSQL と Redis を共有します。](assets/photo-app.svg)

図に登場する .NET API と集計ワーカーは同じプロセスで動きます。最初の図の矢印はサービスの呼び出しを、次の図の矢印はイベントが検索ランキングに反映されるまでのデータの流れを示します。Kafka UI ではトピックを、Kibana では登録済みのイベントを確認できます。

## プロジェクトの役割

| プロジェクト | 担当範囲 |
| --- | --- |
| [WebApi](../backend-dotnet/WebApi/) | コントローラー、JWT 認証、入力検証、ミドルウェア、依存性注入 |
| [Application](../backend-dotnet/Application/) | コマンドとクエリの処理、DTO、イベント、インターフェース |
| [Domain](../backend-dotnet/Domain/) | エンティティと `PostCaption`、`PostVisibility` などのドメインルール |
| [Persistence](../backend-dotnet/Persistence/) | EF Core リポジトリ、PostgreSQL のスキーマとマイグレーション |
| [Infrastructure](../backend-dotnet/Infrastructure/Services/) | Blob、キャッシュ、Elasticsearch、Kafka、検索語の集計、推薦サービスとの通信 |

## リクエストの流れ

- **投稿の作成。** `POST /api/posts` はマルチパート形式のファイルを `UploadFile` に変換します。[作成ハンドラー](../backend-dotnet/Application/Commands/Posts/CreatePostCommandHandler.cs)は画像をアップロードし、ハッシュタグを処理してから投稿を PostgreSQL に保存します。続いて投稿のインデックス登録とキャッシュの無効化を試み、コントローラーが作成イベントをキューに入れます。削除時にもイベントを発行しますが、編集時には発行しません。
- **ホームフィード。** `GET /api/posts/feed` は PostgreSQL を直接参照します。自分の投稿は公開範囲を問わず、フォロー中のアカウントの投稿は `Public` と `FollowersOnly` のみを表示します。**投稿を非公開にしても、公開された画像 URL は保護されません。** [BlobService](../backend-dotnet/Infrastructure/Services/BlobService.cs) はコンテナーの作成時に個々の Blob の公開読み取りを要求します。
- **検索。** `GET /api/search?query=coffee` は Elasticsearch を使います。先頭が `#` の場合は代わりに PostgreSQL でタグと投稿の関連を調べます。入力候補はどちらもキャッシュに結果がなければ Elasticsearch から取得します。[インデックス一覧](elasticsearch-indexes.ja.md)も参照してください。
- **探索。** `GET /api/explore` は未ログイン時に PostgreSQL から人気の公開投稿を取得します。ログイン時は、OpenAI のキーと「いいね」した投稿のキャプションがあれば、Node.js がキャプション付きの公開投稿を埋め込みベクトルの類似度で並べます。どちらかがなければ個人向けの順位付けは行わず、新着順で返します。結果が空の場合や、タイムアウトやエラーが発生した場合は、.NET がフォローしていないアカウントの人気の公開投稿を取得します。[推薦の仕組み](recommendation-and-kafka.ja.md)も参照してください。

Blob 操作、データベースへの保存、インデックスの更新、イベントの配信は**単一のトランザクションではありません**。アップロードに失敗すると投稿の作成が中断されることがあります。アップロード後に保存に失敗すれば画像だけが残る場合があります。データベースの更新に成功しても、検索インデックスの更新や削除に失敗すると検索結果に古い情報が残ります。

## キャッシュの動作

[HybridCacheService](../backend-dotnet/Infrastructure/Services/HybridCacheService.cs) はキャッシュと Redis が有効な場合、Redis とプロセス内のメモリの両方に結果を書き込みます。読み取りは Redis を優先し、結果がない場合やエラー時はローカルメモリを参照します。どちらにもなければ元のクエリを実行します。`Cache:UseRedis=false` はこのキャッシュだけをメモリ専用にします。検索語の集計データは別に管理されます。

| キャッシュする結果 | 最長保持時間 |
| --- | --- |
| 公開投稿と保存済み投稿の一覧 | 15 分 |
| 閲覧者ごとの投稿詳細 | 30 分 |
| 入力候補 | 5 分 |
| 結果がある人気検索語 | Redis の集計結果は 1 分、Elasticsearch の集計結果は 5 分 |
| ホームフィード、探索、急上昇検索語 | .NET の処理では結果をキャッシュしない |

設定例では 5 分間参照されない項目も失効します。「いいね」や投稿の編集時にはキーのパターンで関連する詳細や一覧のキャッシュを無効にします。無効化に失敗した場合や、別の API プロセスのメモリに値が残っている場合は、期限が切れるまで古い結果が表示されることがあります。

## イベントと検索語ランキング

![.NET が Kafka の検索イベントを読み、Redis に集計します。読み出せない場合は Logstash が Elasticsearch に保存したイベントを使います。](assets/search-events.svg)

[QueuedEventPublisher](../backend-dotnet/Infrastructure/Services/QueuedEventPublisher.cs) はメモリに最大 1,000 件のイベントを保持し、キューが満杯になると最も古いイベントを破棄します。バックグラウンドで Kafka に送信するため、HTTP リクエストが成功しても、プロセスの終了やブローカーの障害でイベントが失われることがあります。起動時に `Kafka:EnableEventPublishing=false` を指定すると、`NoOpEventService` が選択され、検索語集計用のコンシューマーも起動しません。ブローカー障害時に自動で切り替わる設定ではありません。

- Logstash が投稿、ユーザー、検索の各イベントを Elasticsearch に書き込みます。Kafka Connect は任意の機能 (`--profile connect`) で、シンクコネクターは自動登録されません。
- `SearchTrendStreamProcessor` が有効な場合は、こちらも `search-events` を読み取ります。Redis のソート済みセットに時間帯ごとの検索語の合計を、`:times` ハッシュに区間をミリ秒単位で分割して集計するための情報を保存します。ランキングが空の場合や Redis の読み取りに失敗した場合は Elasticsearch で集計します。連続する 6 時間ずつの比較方法と配信の制約は[検索語の集計](stream-processing.ja.md)を参照してください。

## 起動時の設定

[起動処理](../backend-dotnet/WebApi/Extensions/ServiceExtensions.cs)は既定では `Development` でのみ EF Core マイグレーションを適用します。`Database:ApplyMigrationsOnStartup` を指定すると、その値が優先されます。[デモデータの投入](../infra/seed/README.ja.md)は別の作業です。ローカル設定は[環境設定ガイド](env-and-secrets.ja.md)を参照してください。

<details>
<summary>構成図の作成方法と過去の資料</summary>

`frontend-react` で `npm ci` を実行してから `node scripts/render-architecture.mjs` を実行すると、両方の図を再生成できます。[生成スクリプト](../frontend-react/scripts/render-architecture.mjs)では `react-icons` の Simple Icons を使用しています。

以前の[全体図](assets/jerrygram-architecture.png)と[バックエンドの概念図](assets/backend-architecture.svg)は参考資料です。一部の矢印は現在の実装と異なります。

</details>
