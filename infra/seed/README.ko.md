# Jerrygram 데모 데이터

언어: [English](README.md) | 한국어 | [日本語](README.ja.md)

[seed-jerrygram.ps1](seed-jerrygram.ps1)은 .NET API를 통해 실제 데이터를 저장합니다. 로컬 데모 데이터베이스에서만 실행하세요. [시드 파일](seed-data.json)의 로그인 정보는 공개되어 있습니다. [시드 이미지](images/)는 모의 데이터를 사용하는 [UI 스크린샷](../../frontend-react/README.ko.md)과 다릅니다.

## 처음 실행하기

저장소 루트에서 PowerShell을 열고 Docker Compose와 호스트의 API(.NET 8 SDK)를 실행합니다. 이미 실행 중이면 이 단계는 건너뜁니다.

```powershell
./infra/setup-local.ps1
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml up -d --build --wait --wait-timeout 240
dotnet run --project backend-dotnet/WebApi/WebApi.csproj --launch-profile http
```

설정 스크립트는 기존 파일을 덮어쓰지 않습니다. 기본 구성에는 Azurite Blob Storage(`127.0.0.1:10000`)가 포함되며 OpenAI 키는 필요하지 않습니다. 설정을 변경하려면 [로컬 환경 설정](../../docs/env-and-secrets.ko.md)을 참고하세요.

API가 `http://localhost:5018`에서 실행되면 저장소 루트에서 두 번째 PowerShell 터미널을 열고 실행합니다.

```powershell
./infra/seed/seed-jerrygram.ps1
./infra/seed/verify-jerrygram-demo.ps1
```

새 데이터베이스에서는 `Users: 3`, `Post definitions: 3`, `Search requests attempted: 8`이 표시됩니다. 이 숫자는 새로 추가된 행이나 전송이 완료된 이벤트 수가 아닙니다. EF 마이그레이션은 별도로 `admin` 계정과 환영 게시물을 생성합니다. API를 시작하는 것만으로는 `jerry` 계정이 생기지 않습니다.

| 로그인 이메일 | 공개 게시물 | 활동 |
| --- | --- | --- |
| `jerry@example.com` | Blob 저장소 | Ada와 Linus를 팔로우하고 Ada의 게시물에 좋아요를 누른 뒤 Linus의 게시물을 저장 |
| `ada@example.com` | Kafka 트렌드 | Jerry를 팔로우하고 Jerry의 게시물에 좋아요 |
| `linus@example.com` | 추천 | 다른 계정에 대한 활동 없음 |

[React 앱](../../frontend-react/README.ko.md)에서 [seed-data.json](seed-data.json)의 해당 비밀번호로 로그인합니다. Jerry 계정으로 **Home**과 **Profile > Saved**를 확인하세요. 기존 계정과 충돌해 가입과 로그인에 모두 실패하면 접미사를 붙여 다시 시도합니다. 예: `jerry_seed`, `jerry+seed@example.com`. 검증 결과의 `seedUser.email`에서 실제 로그인 이메일을 확인할 수 있습니다. 접미사를 바꾸면 두 스크립트에 같은 `-CollisionSuffix` 값을 지정하세요.

## 다시 실행하기

기본 실행은 매번 Jerry 계정으로 검색을 8회 요청합니다. `kafka` 3회, `realtime` 2회, `blob storage`, `recommendation`, `events` 각 1회입니다. **검색 횟수를 늘리지 않고** 기존 데이터를 확인하려면 다음과 같이 실행합니다.

```powershell
./infra/seed/seed-jerrygram.ps1 -SkipSearches
./infra/seed/verify-jerrygram-demo.ps1
```

- `logged in existing user`, `post exists`, `Search requests attempted: 0`을 확인합니다. 팔로우, 좋아요, 저장은 현재 상태를 확인하고 누락된 항목만 추가합니다.
- 공개 게시물 첫 페이지(최대 200개)에서 작성자 ID와 본문이 일치하면 업로드를 건너뜁니다. 좋아요와 저장은 같은 페이지에서 시드 계정이 작성한 글 중 본문 일부가 일치하는 첫 게시물을 대상으로 합니다. `skip interaction` 메시지가 있는지 확인하세요. 오래되거나 수정된 게시물은 중복될 수 있고, 일치하는 게시물의 이미지는 교체하지 않습니다.
- `-SkipPosts`는 업로드를 건너뜁니다. `-SkipInteractions`는 팔로우, 좋아요, 저장 **및 검색**을 건너뜁니다. 계정만 준비하려면 두 옵션을 함께 사용하세요.

## 검증 결과 읽기

[verify-jerrygram-demo.ps1](verify-jerrygram-demo.ps1)은 Jerry 계정으로 로그인해 현재 상태를 JSON으로 출력합니다. 성공 여부를 자동 판정하지 않습니다. 반영이 늦어지면 **검증 스크립트만** 다시 실행하세요. `-OutputPath`로 결과를 로컬 파일에 저장할 수 있습니다.

| 필드 | 확인할 내용 |
| --- | --- |
| `recommendService.recommendationMode`, `explore` | 키가 없으면 `recent`로 본문이 있는 최신 공개 게시물을 반환합니다. 키가 있을 때의 `personalized`는 설정 상태이며 점수 계산 성공을 보장하지 않습니다. API가 대신 인기 게시물을 반환할 수도 있습니다. `recommendService.cache.backend`는 캐시 종류이지 적중 여부가 아닙니다. |
| `popularSearches`, `trendingSearches` | 비동기 처리 후 24시간 검색량과 검색이 증가한 단어를 확인합니다. 기존 활동, 캐시, 확인 시점에 따라 결과가 달라집니다. |
| `kafkaTopicOffsets` | 파티션별 끝 오프셋의 합이며 현재 보관 중인 메시지 수가 아닙니다. `null`은 확인할 수 없다는 뜻입니다. 기본값은 Docker의 `-KafkaContainer jg-kafka`입니다. |
| `elasticsearchEventIndices` | `jerrygram-events-*` 인덱스를 확인하세요. 결과가 비어 있거나 오류가 있거나 `recommendService.status`가 `unavailable`이면 해당 서비스를 점검하세요. |

두 스크립트 모두 `-ApiBaseUrl`(기본값 `http://localhost:5018/api`)과 `-SeedDataPath`를 지원합니다. 검증 스크립트는 `-RecommendHealthUrl`과 `-ElasticsearchUrl`도 지원합니다.

## 종료하기

Ctrl+C로 호스트의 API를 종료한 뒤 다음 명령을 실행합니다.

```powershell
docker compose -f docker-compose.yml -f docker-compose.kafka-elk-extended.yml stop
```

이름이 지정된 볼륨은 유지됩니다. 두 스크립트 모두 데이터를 삭제하거나 실패 전에 저장된 내용을 되돌리지 않습니다. 볼륨을 삭제하면 같은 볼륨에 있는 다른 데이터도 사라집니다.
