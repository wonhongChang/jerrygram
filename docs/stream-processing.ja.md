# Kafka と Redis による検索トレンドの集計

Language: [English](stream-processing.md) | [한국어](stream-processing.ko.md) | 日本語

.NET バックエンドは専用のコンシューマーグループで Kafka の `search-events` を読み取り、人気検索語と急上昇検索語の集計に使う検索回数を Redis に記録します。Redis の結果が空の場合や読み取りに失敗した場合は、`PopularSearchService` が Elasticsearch で集計します。

## フロー

```mermaid
sequenceDiagram
    participant Web as React Search UI
    participant Api as .NET API
    participant Kafka as Kafka search-events
    participant Processor as SearchTrendStreamProcessor
    participant Redis as Redis buckets
    participant ES as Elasticsearch fallback

    Web->>Api: GET /api/search?query=coffee
    Api->>Kafka: publish SearchEvent
    Processor->>Kafka: consume SearchEvent
    Processor->>Redis: increment term total and timestamp count
    Web->>Api: GET /api/search/popular
    opt Popular result cache miss
        Api->>Redis: read rolling window
        opt Empty result or Redis read failure
            Api->>ES: page through search term counts
        end
    end
    Api-->>Web: ranked search terms
```

## 移動する集計期間と順位

キャッシュから結果を返す場合を除き、リクエストごとに UTC の終了時刻をミリ秒単位で一度だけ決め、Redis と Elasticsearch で共有します。イベントの発生時刻を基準に、開始時刻を含み、終了時刻を含まない区間 `[start, end)` を使います。集計期間は Redis のバケット境界ではなく、リクエスト時刻に合わせて移動します。

- **人気検索語**（`/api/search/popular`）: 指定期間（既定は 24 時間）の検索回数が多い順に並べます。
- **急上昇検索語**（`/api/search/popular/trending`）: 直近 6 時間とその前の 6 時間を比較します。検索記録のない期間は 0 回とし、増加数（`今回の回数 - 前回の回数`）が正の検索語だけを残します。増加数が多い順に並べ、同じ場合は今回の検索回数が多い順に並べます。レスポンスの `count` は増加数ではなく、今回の期間の検索回数です。

例えば 14:37 UTC の場合、前の期間は `[02:37, 08:37)`、直近の期間は `[08:37, 14:37)` です。`08:36:59.999` のイベントは前の期間にだけ、`08:37:00.000` のイベントは直近の期間にだけ含まれます。`14:37:00.000` のイベントは対象外です。

どちらの読み取り経路でも検索語の前後の空白を除き、`ToLowerInvariant()` で小文字に変換します。空の検索語は除外し、大文字と小文字を区別せずに回数を合算します。どちらのランキングも同点の場合は検索語を `OrdinalIgnoreCase` の昇順に並べます。並べ替えた後で `limit` を適用し、1 から連番で順位を付けます。

## 集計対象

数える単位は利用者数や検索ボタンを押した回数ではなく、記録されたリクエストです。通常検索、ハッシュタグ検索、入力候補の取得が対象です。`week` で入力を止めてから `weekend` を検索すると両方が集計される場合があります。`coffee` と `#coffee` は別の語です。

[イベント生成](../backend-dotnet/WebApi/Controllers/SearchController.cs) · [画面のリクエスト](../frontend-react/src/pages/SearchPage.tsx)

## 再検証：1ミリ秒の差で首位が変わる例

以前は Redis で境界を含む1時間を両方の期間に加算していました。代替集計では検索回数の上位だけを先に選んでいたため、件数が少なくても伸びの大きな語を見落とす場合がありました。両経路で[期間](../backend-dotnet/Infrastructure/Services/SearchTrendWindow.cs)と[順位の規則](../backend-dotnet/Infrastructure/Services/SearchTrendRanking.cs)を統一しました。

2026-12-16 に独立した Docker 環境で時刻を14:37（UTC）に固定し、応答キャッシュを使わずに検証しました。`커피`（コーヒー）は10回から11回へ、`산책`（散歩）は2回から7回へ増えました。散歩を境界の1ミリ秒前に4件、境界ちょうどに1件追加しました。

| 累計入力 | 追加入力 | 散歩の増加数 | 両経路の急上昇1位 |
| ---: | --- | ---: | --- |
| 30 | 初期データ | 7 − 2 = +5 | 散歩 |
| 34 | 4 × `08:36:59.999` | 7 − 6 = +1 | コーヒー（直近11回対7回） |
| 35 | 1 × `08:37:00.000` | 8 − 6 = +2 | 散歩 |
| 39 | 24時間の両端付近に4件 | 8 − 6 = +2 | 散歩 |

両方の処理が追いついた4時点で、人気順と急上昇の件数・順位が一致しました。これは独立した結合検証であり、速度測定や CI での実クラスタ試験ではありません。

[境界テスト](../backend-dotnet/Infrastructure.Tests/SearchTrendWindowTests.cs) · [代替集計のテスト](../backend-dotnet/Infrastructure.Tests/PopularSearchServiceTests.cs) · [ローカル検証](recommendation-and-kafka.ja.md)

## Redis モデル

1 本の Lua スクリプトで、UTC 基準のバケット（`BucketMinutes`、既定は 60 分）ごとに 2 つのキーを更新します。既定のプレフィックスでは次のようになります。

```text
jg:search-trends:yyyyMMddHHmm
jg:search-trends:yyyyMMddHHmm:times
```

バケット全体が 1 つの期間に収まる場合は、ソート済みセットから検索語別の合計を読み取ります。バケットの途中に開始時刻、期間の境界、終了時刻のいずれかがある場合は、合計の代わりに `:times` ハッシュを読み取ります。各フィールドは `<バケット開始からの経過ミリ秒>:<検索語>` の組み合わせごとの検索回数です。これにより、進行中のバケットでも期間内のイベントだけを集計できます。両方のキーは最終書き込みから `RetentionHours + 2` 時間後に失効します。

時刻と検索語の組み合わせが多いと、ハッシュのフィールド数がイベント数に近づき、メモリ使用量も増えます。期間の境界ではハッシュ全体を読み取ります。バケットを短くすると境界ごとに読み取る詳細データが減る一方、期間全体で読み取るキーの数は増えます。

旧バージョンのバケットも、全体を集計する場合は既存の合計を使えます。一部だけを集計する必要があるバケットに合計しかなく、時刻の内訳がない場合は、結果全体を Elasticsearch で再集計します。既存のバケットに新しいイベントを書き込む際は、ハッシュに `legacy` と記録し、不完全な内訳を全履歴として扱わないようにします。

Redis から合計のキーだけが消えた場合は、残った時刻別の内訳でバケット全体を読み取り、新しい検索も内訳にだけ加算します。新しい検索しか含まない合計を作り直すことはありません。両方のキーが消えた場合は、検索がなかったバケットと区別できません。

## Elasticsearch へのフォールバック

必要な期間ごとに `@timestamp` で検索イベントを絞り込み、`searchTerm.keyword` の複合集計（composite aggregation）の結果を `after_key` で 1 ページ最大 1,000 件ずつ取得します。全検索語を取得してから順位を付けるため、検索回数の上位に入らない急上昇検索語も拾えます。検索語の種類が多いほど、リクエスト数と集計用のメモリ使用量が増えます。1 ページでも取得に失敗した場合、タイムアウトした場合、応答が不完全な場合は結果全体を破棄します。前の期間の取得失敗を検索 0 回とはみなしません。

## 設定

```json
{
  "SearchTrendStreamProcessor": {
    "Enabled": true,
    "BootstrapServers": "localhost:19092",
    "Topic": "search-events",
    "ConsumerGroup": "jerrygram-search-trend-processor",
    "ClientId": "jerrygram-search-trend-processor",
    "AutoOffsetReset": "Earliest",
    "PollTimeoutMs": 1000,
    "RetentionHours": 168,
    "BucketMinutes": 60
  }
}
```

## 運用メモ

- 正常なイベントは Redis 更新後に Kafka のオフセットをコミットします。形式が不正なメッセージは読み飛ばしてコミットします。Redis への書き込みに失敗した場合は警告を記録しますが、そのイベントの再処理は保証されません。
- 対象イベントと終了時刻が同じなら順位も同じです。ただし、Kafka の消費遅延、Elasticsearch の索引作成の遅れ、イベントの欠落や重複処理、リクエスト時刻の違いにより、取得結果が異なることがあります。
- キャッシュが有効な場合、人気検索語の結果は Redis から取得した場合は最大 1 分間、Elasticsearch で集計した場合は最大 5 分間キャッシュします。このサービスは急上昇検索語の結果をキャッシュしません。
