# Jerrygram

Jerrygram は日々の出来事を写真で共有する SNS です。**Home** でフォロー中の友人の近況を見たり、**Explore** で新しい写真に出会ったり。気に入った写真のタグを **Search** で検索すれば、同じテーマの投稿も見つかります。

[English](README.md) | [한국어](README.ko.md) | 日本語

[![Build and test](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml/badge.svg)](https://github.com/wonhongChang/jerrygram/actions/workflows/ci.yml)

[アーキテクチャ](#アーキテクチャ) · [ローカルで試す](#ローカルで試す) · [開発ガイド](#開発ガイド)

![Jerrygram の Explore に並ぶ富士山、いちごのケーキ、海沿いの電車、コーヒー、桜並木、東京タワーの写真。](docs/assets/screenshots/jerrygram-explore.png)

**「ここ、富士駅の近くですか？」** Ada の写真に Linus がコメントすると、北口から歩いてすぐだと返事が届きました。行ってみたい場所の投稿はブックマークしておくと、**プロフィール → Saved** から見返せます。自分で写真を投稿するときには、全員に公開するかフォロワーだけに見せるかを選べます。

| 写真の下で交わすコメント | タグを添えて公開範囲を選択 |
| --- | --- |
| ![写真の下で交わすコメント](docs/assets/screenshots/jerrygram-detail.png) | ![タグを添えて公開範囲を選択](docs/assets/screenshots/jerrygram-create.png) |

<details>
<summary>ホーム、プロフィール、検索、新規登録の画面を見る</summary>

| フォロー中の人の投稿 | プロフィールと保存した投稿 |
| --- | --- |
| ![フォロー中の人の投稿](docs/assets/screenshots/jerrygram-feed.png) | ![プロフィールと保存した投稿](docs/assets/screenshots/jerrygram-profile.png) |

| タグ検索と検索トレンド | 新規登録 |
| --- | --- |
| ![タグ検索と検索トレンド](docs/assets/screenshots/jerrygram-search.png) | ![新規登録](docs/assets/screenshots/jerrygram-register.png) |

[画面の再現方法と写真の出典](frontend-react/README.ja.md)

</details>

画面は React アプリにサンプルデータを表示して撮影しました。[ローカルデモ](infra/seed/README.ja.md)では、3つのアカウントと別の投稿3件を使って、フォローや「いいね」、保存を試せます。

## アーキテクチャ

### 投稿した写真が Home と Explore に届くまで

![React が ASP.NET Core を呼び出し、API と Node.js の推薦サービスが PostgreSQL と Redis を共有します。](docs/assets/photo-app.svg)

写真は **Azure Blob Storage** に、写真の URL、投稿の本文、公開範囲、フォロー関係は **PostgreSQL** に保存します。Home には自分とフォロー中の人の投稿が新着順に並びます。フィードが空の場合には、代わりに公開投稿を表示します。

**Explore ではフォローしていない人の写真にも出会えます。** ログイン後は Node.js が本文のある公開投稿を新しい順に最大100件取得します。個人向けの推薦では、最近「いいね」した投稿と候補の投稿の本文を比べ、意味が近いものを上位に並べます。画像やブックマークは使いません。OpenAI のキーや比較できる本文がなければ新着順で、推薦の取得に失敗した場合や結果が空の場合はフォローしていない人の人気投稿を表示します。

### 写真を探すと、検索ランキングにも反映されます

![.NET が Kafka の検索イベントを読み、Redis に集計します。読み出せない場合は Logstash が Elasticsearch に保存したイベントを使います。](docs/assets/search-events.svg)

`#weekend` と入力すると、API は PostgreSQL からそのタグの投稿を探します。通常の本文検索には Elasticsearch を使います。どちらの検索でもランキングの更新を待つ必要はありません。

検索と並行して、.NET API は **Kafka** に検索イベントを送ります。API 内のワーカーが **Redis** に検索回数を集計し、集計結果が空の場合や読み取りに失敗した場合は、Logstash が Elasticsearch に保存した履歴を使います。検索画面の表示中は10秒ごとに順位を取得しますが、集計やキャッシュの影響で反映が遅れることがあります。

## ローカルで試す

Docker Compose v2、.NET 8 SDK、Node.js 20 または 22、npm、PowerShell が必要です。各ターミナルでは最初にリポジトリのルートに移動してください。データストア、Kafka、監視ツール、推薦サービスは Docker で、.NET API と React 開発サーバーはホストで起動します。OpenAI のキーは任意です。

> デモには公開してもよい写真を使ってください。フォロワー限定の投稿でも、画像の URL を知っている人は写真を開ける場合があります。OpenAI のキーを設定すると、推薦に使う投稿の本文が OpenAI に送信され、料金が発生することがあります。

**1. インフラと API を起動**

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

セットアップでは未作成のファイルだけを作ります。HTTP プロファイルは開発環境でデータベースのマイグレーションを実行します。写真の保存には Azure Blob のローカルエミュレーター Azurite を使うため、クラウドのアカウントは不要です。 [実行ポリシー・設定・ポートの競合](docs/env-and-secrets.ja.md)

**2. 別のターミナルで Web アプリを起動**

```powershell
cd frontend-react
npm ci
npm start
```

[Jerrygram](http://localhost:13000) で新規登録するか、次の手順でデモ用のアカウントを作ります。開発環境では [Swagger](http://localhost:5018/swagger) で API を確認できます。

**3. 任意：3つ目のターミナルでデモデータを追加**

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

新しいローカル DB にデータを入れた後、`jerry@example.com` / `Jerrygram123!` でログインできます。既存のユーザーと重複すると `jerry+seed@example.com` になる場合があるため、出力を確認してください。再実行時に検索8件を追加したくない場合は `-SkipSearches` を付けます。

**ログイン後の確認：** Home にフォロー中の Ada と Linus の投稿が、プロフィールの Saved に Linus の投稿が表示されます。集計が終わると、デモで実行した `kafka` 3回と `realtime` 2回の検索が Search に反映されます。反映が遅い場合は、データを追加せず検証スクリプトだけを再実行してください。

各サーバーのターミナルで Ctrl+C を押し、ルートで次を実行します。データ用のボリュームは残ります。

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

## 開発ガイド

| 知りたいこと | 関連ドキュメント |
| --- | --- |
| フィードに表示する投稿はどこで決まる？ | [React と TypeScript](frontend-react/README.ja.md) · [ASP.NET Core](backend-dotnet/README.ja.md) · [バックエンド構成](docs/backend-architecture.ja.md) |
| 「いいね」は次のおすすめにどう影響する？ | [Node.js のスコア計算と埋め込み](jerrygram-recommend/README.ja.md) · [推薦と Kafka](docs/recommendation-and-kafka.ja.md) |
| 人気と急上昇はどう違う？ | [24時間の検索回数と6時間の増加数](docs/stream-processing.ja.md) · [Elasticsearch インデックス](docs/elasticsearch-indexes.ja.md) |
| ポートの変更やデモデータの再登録は？ | [環境設定](docs/env-and-secrets.ja.md) · [デモデータ](infra/seed/README.ja.md) |
| Java はどこで使う？ | [Java 21 と Spring Boot](backend-java/README.ja.md) で実装した別の API が PostgreSQL を共有します。標準構成では起動しません。 |

[CI](.github/workflows/ci.yml) ではビルドと自動テストを実行します。Playwright は模擬 API 応答を使って画面を確認します。サービス間の連携は別の Docker 環境で検証しました。

<details>
<summary>写真のアップロードと検索語の集計に関する検証結果</summary>

- [新しい環境でのデモ](docs/recommendation-and-kafka.ja.md)：投稿した写真3枚はすべて HTTP 200 で取得できました。検索8回の後、Kafka の終了オフセットは8、Elasticsearch の検索イベントは8件でした。OpenAI のキーを使っていないため、個人向け推薦の品質は評価していません。
- [集計期間の境界テスト](docs/stream-processing.ja.md)：境界での二重集計と代替集計での順位の違いを修正し、合成イベント計39件を4段階で追加しました。各段階で人気・急上昇ともに Redis と Elasticsearch の順位と回数が一致しました。

</details>
