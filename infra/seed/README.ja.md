# Jerrygram デモデータ

言語: [English](README.md) | [한국어](README.ko.md) | 日本語

[seed-jerrygram.ps1](seed-jerrygram.ps1) は .NET API 経由で実際にデータを書き込みます。ローカルのデモ用データベースでのみ実行してください。[シードファイル](seed-data.json) のログイン情報は公開されています。[シード画像](images/) はモックデータを使った [UI の画面例](../../frontend-react/README.ja.md) とは異なります。

## 初回の実行

リポジトリのルートで PowerShell を開き、Docker Compose とホスト上の API（.NET 8 SDK）を起動します。すでに起動していればこの手順は不要です。

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

セットアップは既存ファイルを上書きしません。既定の構成には Azurite Blob Storage（`127.0.0.1:10000`）が含まれ、OpenAI キーは不要です。設定を変更する場合は [ローカル環境の設定](../../docs/env-and-secrets.ja.md) を参照してください。

API が `http://localhost:5018` で起動したら、リポジトリのルートで別の PowerShell を開きます。

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

新しいデータベースでは `Users: 3`、`Post definitions: 3`、`Search requests attempted: 8` と表示されます。これらは新規レコード数や配信済みイベント数ではありません。EF のマイグレーションは別途 `admin` アカウントと歓迎の投稿を作成します。API を起動するだけでは `jerry` は作成されません。

| ログイン用メールアドレス | 公開投稿 | 操作 |
| --- | --- | --- |
| `jerry@example.com` | Blob ストレージ | Ada と Linus をフォローし、Ada の投稿にいいね、Linus の投稿を保存 |
| `ada@example.com` | Kafka のトレンド | Jerry をフォローし、Jerry の投稿にいいね |
| `linus@example.com` | おすすめ | 他のアカウントへの操作なし |

[React アプリ](../../frontend-react/README.ja.md) に [seed-data.json](seed-data.json) の該当するパスワードでログインします。Jerry で **Home** と **Profile > Saved** を確認してください。既存アカウントと競合して登録とログインの両方に失敗すると、接尾辞を付けて再試行します。例: `jerry_seed`、`jerry+seed@example.com`。検証結果の `seedUser.email` で実際のログインアドレスを確認できます。接尾辞を変更する場合は両方のスクリプトに同じ `-CollisionSuffix` を指定してください。

## 再実行

既定では毎回 Jerry として 8 回検索します。内訳は `kafka` が 3 回、`realtime` が 2 回、`blob storage`、`recommendation`、`events` が各 1 回です。**検索数を増やさずに**既存データを確認するには、次のように実行します。

```powershell
./infra/seed/seed-jerrygram.ps1 -SkipSearches
./infra/seed/verify-jerrygram-demo.ps1
```

- `logged in existing user`、`post exists`、`Search requests attempted: 0` を確認します。フォロー、いいね、保存は現在の状態を確認し、未実施の操作だけを行います。
- 公開投稿の最初のページ（最大 200 件）で投稿者 ID と本文が一致するとアップロードを省略します。いいねと保存の対象は、同じページでシードアカウントの投稿のうち本文の一部が一致した最初の 1 件です。`skip interaction` の表示がないか確認してください。古い投稿や編集済みの投稿は重複する可能性があります。一致した投稿の画像は置き換えません。
- `-SkipPosts` はアップロードを省略します。`-SkipInteractions` はフォロー、いいね、保存、**検索**を省略します。アカウントのみ準備するには両方を指定します。

## 検証結果の読み方

[verify-jerrygram-demo.ps1](verify-jerrygram-demo.ps1) は Jerry としてログインし、その時点の状態を JSON で出力します。合否を判定するテストではありません。反映が遅れている場合は**検証スクリプトだけ**を再実行してください。`-OutputPath` を指定すると結果をローカルに保存できます。

| フィールド | 確認する内容 |
| --- | --- |
| `recommendService.recommendationMode`、`explore` | キーがない場合は `recent` で、本文のある公開投稿を新着順に返します。キーがある場合の `personalized` は設定を示すだけで、スコア計算の成功を保証しません。API は代わりに人気投稿を返すことがあります。`recommendService.cache.backend` はキャッシュの種類であり、ヒットの有無ではありません。 |
| `popularSearches`、`trendingSearches` | 非同期処理の完了後、24 時間の検索数と検索数が増加した語を確認します。過去の操作、キャッシュ、確認時刻により結果は変わります。 |
| `kafkaTopicOffsets` | 各パーティションの末尾オフセットの合計であり、保持中のメッセージ数ではありません。`null` は取得できなかったことを示します。既定では Docker の `-KafkaContainer jg-kafka` を使います。 |
| `elasticsearchEventIndices` | `jerrygram-events-*` を確認します。結果が空、エラーがある、または `recommendService.status` が `unavailable` の場合は、該当するサービスを確認してください。 |

両スクリプトで `-ApiBaseUrl`（既定値 `http://localhost:5018/api`）と `-SeedDataPath` を指定できます。検証スクリプトでは `-RecommendHealthUrl` と `-ElasticsearchUrl` も指定できます。

## 終了

Ctrl+C でホスト上の API を停止し、次を実行します。

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

名前付きボリュームは残ります。どちらのスクリプトもデータの削除や途中で失敗した処理の取り消しは行いません。ボリュームを削除すると同じボリューム内のほかのデータも失われます。
