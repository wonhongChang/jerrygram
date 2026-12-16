# Jerrygram React 프론트엔드

언어: [English](README.md) | 한국어 | [日本語](README.ja.md)

Jerrygram의 React + TypeScript 웹 UI입니다. 회원가입과 로그인, 사진 피드, 게시물 작성, 댓글, 프로필, 저장한 게시물, 탐색, 검색 트렌드, 알림을 지원합니다.

## 기술 스택

- React 18
- TypeScript
- React Router
- Axios
- Tailwind CSS
- React Icons
- Playwright E2E 테스트

## 로컬 환경

Node.js와 npm을 준비하고 `frontend-react/`에서 아래 명령을 실행합니다. CI는 Node.js 20을 사용합니다. 실제 데이터를 사용하려면 먼저 [.NET API와 관련 서비스](../README.ko.md)를 실행하세요.

```powershell
npm ci
if (!(Test-Path .env)) { Copy-Item .env.example .env }
npm start
```

[localhost:13000](http://localhost:13000)에서 앱을 엽니다. 예시 `.env`의 설정은 다음과 같습니다.

```env
PORT=13000
REACT_APP_API_URL=http://localhost:5018/api
```

다른 API에 연결하려면 `REACT_APP_API_URL`에 `/api`를 포함한 기본 URL을 지정하고, API의 CORS 설정에서 웹 앱의 주소를 허용한 뒤 개발 서버를 재시작하세요. 이 변수가 없으면 .NET API 주소인 `http://localhost:5018/api`를 사용합니다. `REACT_APP_*` 값은 브라우저 번들에 포함되므로 비밀 정보를 넣지 마세요.

## 테스트와 스크린샷

`npm ci`를 마친 뒤 별도 터미널에서 `frontend-react/`로 이동해 아래 명령을 실행합니다. Chromium은 Playwright 버전마다 한 번만 설치하면 됩니다.

```powershell
npm run test:ci
npm run build
npx playwright install chromium
npm run e2e
npm run screenshots
```

Playwright는 `http://127.0.0.1:13002`(`E2E_PORT`)에서 React 서버를 시작하거나 이미 실행 중인 서버를 사용합니다. [브라우저 테스트](e2e/jerrygram.spec.ts)는 [모의 API 응답](e2e/fixtures/jerrygramApi.ts)으로 회원가입, 좋아요, 검색 화면을 확인합니다. 실제 Kafka나 Redis의 동작은 검증하지 않습니다.

[스크린샷 스크립트](scripts/capture-screenshots.mjs)는 `node_modules/.cache/`에 앱을 빌드하고 Playwright로 요청을 가로채 빌드 파일과 모의 데이터를 제공합니다. 실행 중인 서버, API 키, Docker 스택, 실제 사진 업로드 없이 [로컬 사진과 출처 목록](scripts/photos/README.md)을 바탕으로 [문서용 화면 7장](../docs/assets/screenshots/)을 갱신합니다.

## 구조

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

## 참고

- `build/`, `playwright-report/`, `test-results/`, `node_modules/`, 로컬 `.env`, 개발 서버 로그는 ignore 대상이며 커밋하지 않습니다.
