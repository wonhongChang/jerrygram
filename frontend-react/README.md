# Jerrygram React Frontend

Language: English | [한국어](README.ko.md) | [日本語](README.ja.md)

React + TypeScript web UI for Jerrygram. It supports sign-up and login, the photo feed, posting, comments, profiles, saved posts, Explore, search trends and notifications.

## Stack

- React 18
- TypeScript
- React Router
- Axios
- Tailwind CSS
- React Icons
- Playwright E2E tests

## Local Environment

Run these commands from `frontend-react/` using Node.js and npm (CI uses Node.js 20). For the live app, first start the [.NET API and its dependencies](../README.md).

```powershell
npm ci
if (!(Test-Path .env)) { Copy-Item .env.example .env }
npm start
```

Open [localhost:13000](http://localhost:13000). The example `.env` sets:

```env
PORT=13000
REACT_APP_API_URL=http://localhost:5018/api
```

To use another API, set `REACT_APP_API_URL` to its base URL including `/api`, allow the web origin in the API's CORS configuration, and restart the dev server. Without this variable the client targets the .NET API at `http://localhost:5018/api`. Never put secrets in `REACT_APP_*` variables: they become part of the browser bundle.

## Tests and Screenshots

After `npm ci`, run the following in a separate terminal in `frontend-react/`. Install Chromium once per Playwright version.

```powershell
npm run test:ci
npm run build
npx playwright install chromium
npm run e2e
npm run screenshots
```

Playwright starts or reuses a React server at `http://127.0.0.1:13002` (`E2E_PORT`). The [browser tests](e2e/jerrygram.spec.ts) use [mock API responses](e2e/fixtures/jerrygramApi.ts) for registration, likes and search. They check the UI, not the live Kafka or Redis pipeline.

[Screenshot capture](scripts/capture-screenshots.mjs) builds the app in `node_modules/.cache/` and serves the build and mock data through Playwright request interception. It needs no running server, API key, Docker stack or real uploads. It refreshes seven [documentation screenshots](../docs/assets/screenshots/) using [local photos and credits](scripts/photos/README.md).

## Structure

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

## Notes

- `build/`, `playwright-report/`, `test-results/`, `node_modules/`, local `.env`, and dev server logs are ignored and should not be committed.
