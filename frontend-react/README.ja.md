# Jerrygram React フロントエンド

Language: [English](README.md) | [한국어](README.ko.md) | 日本語

Jerrygram の React + TypeScript 製 Web UI です。アカウント登録とログイン、写真フィード、投稿、コメント、プロフィール、保存済み投稿、Explore、検索トレンド、通知に対応しています。

## 技術スタック

- React 18
- TypeScript
- React Router
- Axios
- Tailwind CSS
- React Icons
- Playwright E2E テスト

## ローカル環境

Node.js と npm を準備し、`frontend-react/` で次のコマンドを実行します。CI では Node.js 20 を使用しています。実際のデータを使う場合は、先に [.NET API と関連サービス](../README.ja.md) を起動してください。

```powershell
npm ci
if (!(Test-Path .env)) { Copy-Item .env.example .env }
npm start
```

[localhost:13000](http://localhost:13000) を開きます。`.env` の設定例は次のとおりです。

```env
PORT=13000
REACT_APP_API_URL=http://localhost:5018/api
```

別の API を使う場合は、`REACT_APP_API_URL` に `/api` を含むベース URL を指定し、API の CORS 設定で Web アプリのオリジンを許可してから開発サーバーを再起動します。変数を指定しない場合は .NET API の `http://localhost:5018/api` に接続します。`REACT_APP_*` の値はブラウザ向けのコードに含まれるため、機密情報は設定しないでください。

## テストとスクリーンショット

`npm ci` の完了後、別のターミナルで `frontend-react/` に移動して次を実行します。Chromium のインストールは Playwright のバージョンごとに一度だけ必要です。

```powershell
npm run test:ci
npm run build
npx playwright install chromium
npm run e2e
npm run screenshots
```

Playwright は `http://127.0.0.1:13002`（`E2E_PORT`）で React サーバーを起動するか、すでに起動しているサーバーを使います。[ブラウザテスト](e2e/jerrygram.spec.ts) は [API のモック応答](e2e/fixtures/jerrygramApi.ts) を使って登録、いいね、検索の UI を確認します。実際の Kafka や Redis の動作は検証しません。

[撮影スクリプト](scripts/capture-screenshots.mjs) は `node_modules/.cache/` にアプリをビルドし、Playwright でリクエストを受け取ってビルド済みファイルやモックデータを返します。サーバーの起動、API キー、Docker、写真のアップロードは不要です。[ローカルの写真と出典](scripts/photos/README.md) を使い、[ドキュメント用の画面 7 枚](../docs/assets/screenshots/) を更新します。

## 構成

```text
src/
|- components/
|  |- layout/
|  |- post/
|  \- ui/
|- contexts/
|- pages/
|- services/
|- types/
|- utils/
|- App.tsx
\- index.tsx

e2e/
|- fixtures/
\- jerrygram.spec.ts
```

## メモ

- `build/`, `playwright-report/`, `test-results/`, `node_modules/`, ローカル `.env`, 開発サーバーログは ignore 対象で、コミットしません。
