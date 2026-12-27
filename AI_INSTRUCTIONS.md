# AI_INSTRUCTIONS.md

이 문서는 Project Cozy 저장소에서 작업하는 모든 사람과 AI 도구를 위한 공통 원칙입니다. 도구별 진입 파일(Claude Code는 `CLAUDE.md`, Codex는 `AGENTS.md`)이 세션 시작 때 이 문서를 불러오므로 **어떤 작업이든 알아야 하는 것만** 담습니다.

세부 규칙은 `.claude/rules/`로 분리되어 있습니다. 어느 층에 무엇을 적는지는 §4를 봅니다.

이 문서와 규칙 파일에서 "Claude"는 이 저장소에서 일하는 AI 작업자를 뜻하고, Codex도 여기에 듭니다. 도구 이름(`mcp__*` 같은 도구, `claude -w` 같은 명령)이 붙은 지시만 그 도구 전용입니다.

---

## 1. 프로젝트 개요

**Project Cozy** (가제) — 바탕화면에서 동작하는 방치형 데스크톱 컴패니언 / 클리커 게임.

**최우선 가치**: 애매한 기능보다 최적화가 우선입니다. 데스크톱에 항상 떠 있는 게임이므로 리소스 점유율이 곧 사용자 경험입니다. 이 한 줄이 아래 씬 전략과 코드 스타일의 근거입니다.

**기획은 Figma와 Notion에서 작업하고, 그쪽이 정답입니다.** 저장소에서는 기획 문서를 고치지 않습니다. `Docs/Planning/`에 있는 것은 개발자가 1차로 해석해 옮겨둔 사본이라, 원본과 어긋나면 Figma·Notion이 이깁니다. 컨셉·타겟·BM과 마일스톤은 `README.md`를 봅니다.

### 기술 스택

| 항목 | 값 |
|---|---|
| Engine | Unity **6000.3.29f1** (Unity 6) |
| Render Pipeline | URP 2D (17.3) |
| Input | New Input System (1.20) |
| 주요 2D 패키지 | 2D Animation, Aseprite Importer, PSD Importer, SpriteShape, Tilemap Extras |
| 비동기 | UniTask 2.5.11 (로컬 패키지) |
| 빌드 타겟 | Windows x86_64 (추후 확장 가능) |

> 정확한 패키지/Editor 버전은 [Project_Cozy/Packages/manifest.json](Project_Cozy/Packages/manifest.json), [Project_Cozy/ProjectSettings/ProjectVersion.txt](Project_Cozy/ProjectSettings/ProjectVersion.txt) 참조.

---

## 2. 씬 관리 전략

**`GameScene`(메인 씬)의 오브젝트 구조는 최대한 얇게 씁니다.** UI와 시스템은 프리팹으로 빼서 씬에는 인스턴스만 남깁니다. 목적은 여러 작업을 병렬로 진행할 수 있게 하는 것입니다 — `.unity`는 자동 머지가 안 되므로 씬이 두꺼울수록 동시 작업이 손으로 푸는 충돌로 이어집니다. 같은 시스템을 테스트 씬에서 값 그대로 다시 쓰기 위해서이기도 합니다. 지금 GameScene의 Environment·UIRoot·EventSystem과 Platform 아래 오브젝트는 아직 씬에 직접 만들어져 있고, Systems와 World 아래는 프리팹 인스턴스입니다. 새 UI와 시스템은 프리팹으로 만들고, 씬에 직접 만드는 오브젝트를 늘리지 않습니다.

**새 씬 오브젝트는 루트의 역할에 맞춰 둡니다** — 씬에 놓아 두는 월드 그림은 World, 상주하는 그림이 없는 씬 단일 시스템은 Systems 아래에 프리팹 인스턴스로 오브젝트 하나에 하나씩 두고, Platform에는 Platform 계층(`Scripts/Platform/`)의 컴포넌트만 둡니다. 어느 루트와 오브젝트를 열지 이름만 보고 알 수 있게 하려는 것입니다. 그 밖의 루트, 적용자를 어디에 붙이는지, 프리팹 밖을 가리키는 참조를 어떻게 두는지, 빈 오브젝트와 위치값 같은 나머지 규칙과 예외는 [.claude/rules/unity/scenes.md](.claude/rules/unity/scenes.md)의 "루트에 두는 것"·"Systems에 두는 것" 절에 있고, 새 오브젝트를 만들거나 프리팹으로 바꾸는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**프리팹으로 옮기는 것만으로는 부족합니다. 씬 인스턴스에 override를 남기지 않아야 효과가 있습니다.** 지금 씬은 대부분이 UI이고 프리팹화된 패널들조차 override가 씬에 눌러앉아 있어서, 앵커 하나를 손볼 때마다 씬 파일이 더러워집니다. 값을 고칠 일이 있으면 씬 인스턴스가 아니라 프리팹에서 고칩니다. 다만 씬 diff의 override가 모두 정리 대상은 아닙니다. 레이아웃이 크기를 정하는 오브젝트의 0값 override는 Unity가 저장할 때마다 다시 쓰는 것이라 정상이고, 정리할 것은 지워진 오브젝트나 코드에서 사라진 필드를 가리키는 Unused overrides입니다. 구분법은 [.claude/rules/unity/ui-panels.md](.claude/rules/unity/ui-panels.md)의 "씬의 패널 인스턴스에 레이아웃 값이 기록되는 것은 정상이다" 절에 있습니다.

씬 파일을 직접 다룰 때의 규칙은 [.claude/rules/unity/scenes.md](.claude/rules/unity/scenes.md), 누가 어떤 Unity 파일을 고치는지는 [.claude/rules/unity/asset-editing.md](.claude/rules/unity/asset-editing.md), 프리팹을 어디에 둘지는 [.claude/rules/unity/prefabs.md](.claude/rules/unity/prefabs.md)를 봅니다.

**새 캐릭터 프리팹은 루트가 곧 발이어야 합니다** — Visual 자식을 올려 스프라이트 아래 끝을 루트 원점에 맞춥니다. 이유와 나머지 지면 규약은 [.claude/rules/unity/character-ground.md](.claude/rules/unity/character-ground.md)에 있는데, 그 파일은 기존 파일을 열 때만 로드되어 *새로 만드는* 순간에는 발화하지 않으므로 여기 한 줄 둡니다.

**새 캐릭터는 씬에 놓지 않고 `CharacterOwnership`의 대응표에 id와 프리팹을 등록합니다** — 화면에 나오는 캐릭터는 저장 기록이 정합니다. id는 저장 키라 한번 정하면 바꾸지 않습니다. 이유는 [.claude/rules/unity/character-ownership.md](.claude/rules/unity/character-ownership.md)에 있고, 새 캐릭터를 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다(튜토리얼 치즈는 예외 — [tutorial.md](.claude/rules/unity/tutorial.md)).

**마우스로 만지는 새 월드 오브젝트의 판정은 `PolygonCollider2D` + `SpritePhysicsShapeSync`로 그림에서 가져옵니다** — 콜라이더 크기를 숫자로 적어 넣지 않습니다. 이유와 픽셀 검사와의 역할 분담은 [.claude/rules/unity/interaction-hit.md](.claude/rules/unity/interaction-hit.md)에 있고, 새 프리팹을 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**새 장식 프리팹에는 콜라이더를 달지 않습니다** — 장식은 스스로 클릭을 받지 않는 오브젝트라 위 판정 규약의 대상이 아닙니다("항상 위"가 꺼져 있을 때 배경 앞에 놓인 부분은 뒤의 배경이 클릭을 받습니다). 콜라이더가 있으면 그 자리의 바탕화면이 눌리지 않습니다. 이유와 나머지 장식 규약은 [.claude/rules/unity/decoration-placement.md](.claude/rules/unity/decoration-placement.md)에 있고, 새 장식 프리팹을 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**새 장식 상품은 상품 정의의 배치 종류(바닥/자유)와 역할(소품/가구)을 고릅니다** — 기준은 기획자 아이템 리스트의 "바닥 부착 여부"이고, 정하지 않았거나 리스트에 없으면 바닥(기본값)입니다. 가구에 올려두는 소품은 리스트와 상관없이 바닥으로 둡니다(자유로 두면 공중에 놓입니다). 이 분류는 Figma보다 리스트가 정본입니다(§1의 좁은 예외 — 나머지 예외는 아래 문서에 있습니다). 역할은 리스트에 없으므로 정하지 않았으면 None으로 두고, 가구(Support)면 윗면 높이도 맞춥니다. 이유와 리스트 위치는 [.claude/rules/unity/decoration-placement.md](.claude/rules/unity/decoration-placement.md)의 "움직일 수 있는 범위"에 있고, 생성 메뉴로 상품을 새로 만드는 순간에는 열 상품 에셋이 없어 발화하지 않으므로 여기 한 줄 둡니다.

**장식 이동·회수·제거 모드 중에도 보여야 하는 새 패널은 `UIPanel`의 "장식 이동·회수·제거 중에도 보임" 체크를 프리팹에서 켭니다** — 장식 배치 모드는 열린 패널을 잠시 숨기고, 이 세 모드만 체크된 패널을 남깁니다. 이유는 [.claude/rules/unity/ui-panels.md](.claude/rules/unity/ui-panels.md)의 "열림과 잠시 숨김" 절에 있고, 새 패널을 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**새 배경은 아트가 만든 배경 프리팹을 그대로 상품에 연결합니다** — 개발 쪽에서 그림 크기를 다시 맞추지 않습니다. 되풀이되는 무늬 층은 같은 그림을 여러 장 놓지 않고 타일 한 장을 Draw Mode Tiled로 두며(그림 Mesh Type은 Full Rect), 코드가 타일 장수를 늘 뷰포트를 덮게 맞춥니다. 양 끝에 테두리가 있는 층은 Sliced로 두고, 코드가 그 가로를 뷰포트 폭에 맞춥니다. 그림의 아래 끝을 뷰포트 아래 변에 맞추고, 뷰포트 밖은 마스크로 자릅니다. 높이 표준은 500px이지만 배경마다 조금 달라도 됩니다. 나머지 배경 규약은 [.claude/rules/unity/background.md](.claude/rules/unity/background.md)에 있고, 같은 이유로 여기 한 줄 둡니다.

**월드의 px 값(뷰포트·배경 높이·최소 크기 등)은 마스터 캔버스 기준 px이고, 화면에서는 작업 영역 폭 비율로 줄어듭니다** — UI의 CanvasScaler와 같은 배율입니다. 그래픽 탭의 전체 크기(줌)를 바꾸면 월드에만 그 배율이 더 곱해지고, UI는 따라가지 않습니다. 새로 px 크기 필드를 갖는 소비자를 만들 때는 [.claude/rules/unity/viewport-coordinates.md](.claude/rules/unity/viewport-coordinates.md)를 봅니다. 새 파일에는 발화할 규칙이 없어 여기 한 줄 둡니다. 프리팹의 월드 위치값은 ×100 하면 마스터 캔버스 px입니다.

**새 그림은 `Assets/Art/` 아래 쓰는 시스템의 폴더(UI·Characters·Decorations·Backgrounds·World)에 두고, 인스펙터로 직접 참조합니다** — 경로로 읽는 것은 소녀 클립 세트뿐입니다. 안 쓰게 된 그림은 지우지 않고 `Art/Old/`로 옮기며, `Old`의 그림은 새 작업에서 참조하지 않습니다. 새 상품은 프리팹을 `Prefabs/Decorations/`나 `Prefabs/Backgrounds/`에, 썸네일을 `Art/Decorations/Thumbnails/`나 `Art/Backgrounds/Thumbnails/`에 같은 상품 이름으로 둡니다. 이유와 이름 규칙은 [.claude/rules/unity/art-assets.md](.claude/rules/unity/art-assets.md)에 있고, 새 그림을 넣는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**새 그림은 임포트 PPU를 Unity 기본값(100)으로 두고, 시트의 긴 변이 Max Size를 넘지 않게 합니다** — 월드 PPU가 코드 상수 100이라 그대로 두면 그림 1px = 마스터 캔버스 1px가 됩니다. 크기가 안 맞으면 PPU가 아니라 그림을 고칩니다. 지금은 캐릭터만 예외로, 베이스 프리팹 배율로 임시로 줄여 씁니다([character-ground.md](.claude/rules/unity/character-ground.md)). 새 그림을 임포트하는 순간에도 발화할 규칙이 없어 여기 한 줄 둡니다. 이유는 같은 viewport-coordinates.md에 있습니다.

**캐릭터 시트를 더하거나 빼면 메뉴 `Cozy/Art/캐릭터 아틀라스 갱신`을 누릅니다** — 빠뜨려도 그림은 정상으로 나오고 메모리만 더 쓰기 때문에 알아채기 어렵습니다. 캐릭터의 `Image` 폴더에는 애니메이션 시트만 넣고, 도감 툴에 올리는 원본은 `Collection` 폴더에 둡니다(`Image`의 그림은 모두 빌드에 들어갑니다). 이유와 나머지 아틀라스 규약은 [.claude/rules/unity/interaction-hit.md](.claude/rules/unity/interaction-hit.md)에 있고, 새 그림을 넣는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**캐릭터의 소녀 그림은 씬이나 프리팹에서 직접 참조하지 않습니다** — 소녀 클립 세트는 `Assets/Resources/GirlForms/`에 두고 프리팹에는 경로만 적습니다. 직접 참조하면 오류 없이 수십 MB가 늘 메모리에 올라옵니다. 새 동물 시트의 이름은 `animal_`로 시작합니다. 이유는 [.claude/rules/unity/character-girl-form.md](.claude/rules/unity/character-girl-form.md)에 있고, 새 캐릭터를 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**장식 상품을 더하거나 빼거나 장식 프리팹의 그림을 바꾸면 메뉴 `Cozy/Art/장식 아틀라스 갱신`을 누릅니다** — 그림을 바꾼 장식이 가구(Support)면 상품 정의의 윗면 높이도 다시 맞춥니다. 이유는 위와 같고, 규약은 [.claude/rules/unity/decoration-placement.md](.claude/rules/unity/decoration-placement.md)에 있습니다.

**마우스 커서는 한 곳에서만 걸고, 그 그림은 Cursor 타입으로 임포트합니다. 클릭 통과 중인 곳에서 OS 화살표가 보이는 것은 클릭이 바탕화면으로 간다는 신호라 고치지 않습니다** — 지금 어디서 거는지와 이유는 [.claude/rules/unity/ui-panels.md](.claude/rules/unity/ui-panels.md)의 마우스 커서 절에 있고, 새 커서 그림을 넣는 순간과 창 코드·새 커서 코드를 다룰 때는 발화하지 않아 여기 한 줄 둡니다.

**새 배경음악은 `Assets/Audio/BGM/`에, 효과음은 `Assets/Audio/SFX/`에 넣습니다** — 배경음악 폴더에만 Streaming 임포트 프리셋이 자동으로 걸려서, 배경음악을 다른 곳에 넣으면 곡 전체가 메모리에 풀려 상주합니다. 짧은 효과음은 일부러 기본 임포트를 씁니다. **새로 만드는 버튼(새 프리팹이든 기존 프리팹에 더하는 버튼이든)에는 `ButtonClickSfx`를 달고, Navigation은 None, Selected Color는 흰색으로 둡니다**(기본값이면 누른 뒤 어두운 색이 남습니다 — [ui-panels.md](.claude/rules/unity/ui-panels.md)). `ButtonClickSfx`를 달지 않는 버튼의 기준(확정음을 코드가 내는 버튼 등)과 이유, 곡 목록 규약은 [.claude/rules/unity/audio.md](.claude/rules/unity/audio.md)에 있고, 새 음원이나 새 버튼을 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**새 TMP 폰트 에셋은 Multi Atlas Textures를 켭니다** — Dynamic 아틀라스가 한 장뿐이면 꽉 찬 뒤 처음 나오는 글자가 네모(□)가 되고, 한글 UI는 빌드에서도 한 번 실행 중에 한계를 넘습니다. 언어의 대표 폰트로 쓰면 `LocalizedStrings.json`의 `fonts`에도 배율·자간·행간 줄을 넣습니다. OFL 폰트면 라이선스 전문도 `Assets/StreamingAssets/FontLicenses/`에 넣습니다. 이유와 메모리 비용은 [.claude/rules/unity/localization.md](.claude/rules/unity/localization.md)의 폰트 절에 있고, 새 에셋을 만드는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**Unity 파일은 고장 날 가능성으로 나눠 다룹니다** — 프리팹의 크기·위치·정렬·Raycast 같은 이미 있는 값은 사전작업 확인 뒤 Claude가 고칩니다. 구조·참조·씬·새 에셋·에셋 옮기기도 Claude가 고치되, YAML을 손으로 쓰지 않고 `unity` CLI로 열린 에디터 안에서만 고칩니다(옮기기 전에 경로에 기대는 곳을 찾아 알림). 어떤 경로로 고쳐도 깨지는 값(참조가 있는 그림의 스프라이트 모드, 키·id 글자, 그리는 순서, Animator, ProjectSettings 등)은 사용자가 Unity에서 고칩니다. C# 파일은 `.meta`와 함께 옮기되 Editor·Plugins 폴더 경계를 넘기지 않습니다. 등급표에 없는 Unity 파일 종류는 사용자가 고치는 쪽으로 봅니다. 정본은 [.claude/rules/unity/asset-editing.md](.claude/rules/unity/asset-editing.md)이고, 새로 만들기·옮기기처럼 파일을 열지 않는 순간에는 발화하지 않아 여기 한 줄 둡니다.

**`unity` CLI로 열린 에디터에 붙어 확인(상태·컴파일·콘솔·Play·스크린샷·테스트)과 2등급 편집을 합니다** — ProjectSettings·패키지를 바꾸는 명령은 쓰지 않고, 에셋 삭제는 사용자 허락을 받습니다. 빌드는 사용자가 부탁하면 실행하고, Build Profile은 사용자가 바꾸라고 지시했을 때만 바꿉니다. `script eval`·`script run`은 실행할 코드를 메시지에 먼저 보여 줍니다. Pipeline 패키지의 Runtime 토글은 켜지 않습니다(빌드에 서버가 들어감). 이유와 나머지는 asset-editing.md의 "`unity` CLI로 열린 에디터 다루기" 절에 있고, CLI를 부르는 순간에는 열 파일이 없어 발화하지 않으므로 여기 한 줄 둡니다.

**데모·출시처럼 플레이어에게 나눠 주는 빌드는 Development Build를 끄고 만듭니다** — 켜 두면 프로파일러용 포트를 열어 첫 실행 때 방화벽이 네트워크 허용을 묻고, 밸런스도 테스트 값이 나갑니다. 빌드할 때는 열리는 파일이 없어 여기 한 줄 둡니다.

---

## 3. 코드 스타일

코드 스타일의 정본은 [.claude/rules/unity/csharp.md](.claude/rules/unity/csharp.md)이고, 저장·에셋이 기대는 코드를 바꾸는 조건은 [.claude/rules/unity/asset-editing.md](.claude/rules/unity/asset-editing.md)입니다. 이 문서에 규칙을 복사해두지 않습니다 — 두 곳에 적으면 반드시 갈라집니다.

프로젝트 전체에 걸리는 제약 하나만 여기 적습니다. **이 게임은 바탕화면에 항상 떠 있으므로, 매 프레임 할당과 메모리 누수가 곧 사용자 경험을 깎습니다.** §1의 최우선 가치가 코드에 드러나는 지점입니다.

**매 프레임 도는 새 메서드(`Update`·`LateUpdate`·`FixedUpdate`)에는 `[Roslyn.Utilities.PerformanceSensitive("per-frame")]`를 붙입니다** — 붙인 메서드만 할당 검사 분석기가 봅니다. 이유와 예외는 [csharp.md](.claude/rules/unity/csharp.md)의 "분석기" 절에 있고, 새 파일을 만드는 순간에는 csharp.md가 발화하지 않아 여기 한 줄 둡니다.

**밸런스 수치(친밀도·하트·해금 기운·소녀 유지 시간 등)는 프리팹이나 인스펙터가 아니라 `GameBalance` 한 곳에 출시 값과 테스트 값을 함께 둡니다** — 에디터와 Development Build는 테스트 값을, 나머지 빌드는 출시 값(Figma)을 씁니다. 프리팹 값은 코드 기본값을 덮어써서 기획 값이 어디 있는지 흩어지기 때문입니다. 새 수치를 만드는 순간에는 발화할 규칙이 없어 여기 한 줄 둡니다.

**화면에 보이는 문장은 프리팹·코드에 직접 넣지 않고 키로 찾아 씁니다** — 다섯 개 언어로 번역되기 때문입니다. 나머지 규약은 [.claude/rules/unity/localization.md](.claude/rules/unity/localization.md)에 있습니다. 새 UI 스크립트나 새 로컬라이제이션 코드를 만들 때는 그 파일이 발화하지 않을 수 있어 여기 한 줄 둡니다.

**저장·에셋이 이름·순서·경로로 기대는 코드를 바꿀 때는 옛 데이터를 살릴지 버릴지 먼저 정합니다** — 직렬화 필드, 저장 형식 필드, enum 순서, UnityEvent가 부르는 메서드, Animator·셰이더·믹서와 글자가 같아야 하는 이름, 경로 상수, 번역 키가 여기에 듭니다. 그냥 바꾸면 컴파일은 통과하는데 프리팹 값이나 사용자 저장값이 조용히 사라집니다. 절차는 [.claude/rules/unity/asset-editing.md](.claude/rules/unity/asset-editing.md)의 C# 절에 있고, csharp.md는 Editor 스크립트와 LocalizedStrings.json에서 발화하지 않아 여기 한 줄 둡니다.

---

## 4. 문서는 3층이고, 각 층이 담는 것이 다릅니다

| 층 | 위치 | 담는 것 | 로드 시점 |
|---|---|---|---|
| 루트 | `AI_INSTRUCTIONS.md` (이 문서) + 도구별 진입 파일 `CLAUDE.md`·`AGENTS.md` | 이 문서: 프로젝트 *전체*에 영향을 주는 큰 단위 규칙. 씬 전략, 코드 스타일의 정본 위치, 문서 층의 역할, 민감 영역. 진입 파일: 그 도구에만 해당하는 것(로드 방식, 도구 이름) | 세션 시작 시 항상 |
| 중간 | `.claude/rules/*.md` | **사람의 의도** — 왜 코드가 이 모양인지. 기획의 정답은 Figma·Notion이고, 이 층은 개발자가 그것을 1차로 해석한 결과 | `paths`에 매칭되는 파일을 다룰 때 |
| 구현체 | 서브 디렉토리 `CLAUDE.md` | 지금 구현체가 어떻게 되어 있는지. 폴더별 진입점, 사용 금지 항목. 이름은 Claude Code 관례지만 내용은 공통 | 해당 폴더의 파일을 다룰 때 |

**공통 원칙은 이 문서에만 쓰고, 진입 파일에는 그 도구에만 해당하는 것만 씁니다.** 예전에는 `AGENTS.md`가 `CLAUDE.md`의 사본이었는데, 한쪽만 고쳐져 두 도구가 서로 다른 규칙을 읽게 됐습니다. 본문을 한 곳에 두면 이렇게 갈라지지 않습니다. 각 층이 어떻게 로드되는지는 도구마다 달라서 진입 파일에 적습니다.

### 토큰 관리 — 함정 두 가지

**세션 시작에 항상 들어오는 것은 이 문서(진입 파일을 거쳐)와 `paths`가 없는 rules 파일뿐입니다.** `paths`가 있는 rules는 그 글로브에 걸리는 파일을 다룰 때만 들어옵니다.

- **글로브가 남의 패키지를 잡지 않게 합니다.** `**/*.cs` 같은 넓은 글로브는 `Packages/` 안의 외부 소스까지 잡아서, 우리 컨벤션과 무관한 파일을 열 때도 규칙이 따라옵니다.
- **규칙이 필요한 순간에 발화하는지 확인합니다.** 새 프리팹을 어디에 둘지 정하는 규칙을 `**/*.prefab`에 걸어두면, 정작 새로 만들 때는 읽을 `.prefab`이 없어서 발화하지 못합니다. 실제로 그래서 프리팹 대부분이 옛 규칙과 다른 곳에 놓였습니다. 규칙을 쓸 때는 "이 규칙을 어길 수 있는 파일이 내 `paths`에 걸리는가"를 확인하고, 안 걸리면 이 문서처럼 항상 로드되는 곳에 한 줄 둡니다.

### 서브 디렉토리 CLAUDE.md
- [Project_Cozy/Assets/Art/Characters/CLAUDE.md](Project_Cozy/Assets/Art/Characters/CLAUDE.md) — 캐릭터 에셋 폴더
- [Project_Cozy/Assets/Scripts/CLAUDE.md](Project_Cozy/Assets/Scripts/CLAUDE.md) — **코드 작업의 진입점.** 레이어 구분, 폴더별 진입점, 사용 금지 항목
- [Project_Cozy/Assets/Scripts/Character/CLAUDE.md](Project_Cozy/Assets/Scripts/Character/CLAUDE.md) — 캐릭터 상태 머신과 module 구조
- [Project_Cozy/Assets/Scripts/Interaction/CLAUDE.md](Project_Cozy/Assets/Scripts/Interaction/CLAUDE.md) — 마우스 라우팅과 인터랙터블 계약
- [Project_Cozy/Assets/Scripts/PerformanceSetting/CLAUDE.md](Project_Cozy/Assets/Scripts/PerformanceSetting/CLAUDE.md) — 프레임·뷰포트 정책
- [Project_Cozy/Assets/Scripts/Platform/CLAUDE.md](Project_Cozy/Assets/Scripts/Platform/CLAUDE.md) — OS 의존(Win32) 코드 격리 레이어

### .claude/rules/ 인덱스
- `git.md` — `paths` 없음, 항상 로드
- `figma.md` — `paths` 없음, 항상 로드. 기획 원본인 Figma 파일을 어떤 도구로 읽는지. **Figma MCP는 쓰지 않고, 사용자 브라우저로만 읽는다**
- `docs-conventions.md` — 문서·`AI_INSTRUCTIONS.md`·`CLAUDE.md`·`AGENTS.md`·rules를 쓸 때
- `unity/csharp.md`, `unity/scenes.md`, `unity/prefabs.md`, `unity/ui-panels.md`, `unity/platform.md`, `unity/project-settings.md` — 해당 파일을 열 때
- `unity/asset-editing.md` — 누가 어떤 Unity 파일을 고치는가(고장 날 가능성 기준의 세 등급, 사전작업 확인, 저장·에셋이 기대는 C# 바꾸기, 파일 옮기기, git 되돌리기, 게임 버전·TMP 폰트 예외, 캐릭터·장식 아틀라스는 갱신 메서드로만, `unity` CLI로 열린 에디터의 확인·편집 범위). Assets 아래 YAML 에셋·`.meta`, ProjectSettings를 열 때
- `unity/art-assets.md` — 그림을 두는 곳과 참조하는 방식(그림은 `Assets/Art` 한 곳에, 인스펙터 직접 참조와 예외 둘, 안 쓰는 그림은 지우지 않고 `Art/Old`로·새 작업에서 참조하지 않음, 상품 하나의 프리팹·썸네일은 같은 이름). UI·월드·장식·배경·캐릭터 그림, 장식·배경 프리팹을 열 때
- `unity/character-ground.md` — 캐릭터 지면·발 규약. Character 스크립트·캐릭터 프리팹·캐릭터 스프라이트 임포트 설정을 열 때
- `unity/character-ownership.md` — 캐릭터 보유·배치 기록 규약(캐릭터는 씬에 두지 않음, 보유한 캐릭터는 모두 만들고 귀환은 숨기기, id는 저장 키라 불변, 첫 실행은 캐릭터 없이 튜토리얼로 시작, 등장은 뷰포트 확정 후, 해금은 구름 클릭·기준은 도감 정의(튜토리얼 해금만 예외), 도감은 `CharacterId`로 기록을 읽고, 귀환·소환은 `CharacterOwnership`의 메서드로만, 튜토리얼 동안 소녀 변신 금지를 잠시 푸는 정본). `CharacterOwnership`·`CharacterManager`·`CloudController`, 도감 컨트롤러·도감 데이터 모델, GameScene, 캐릭터·구름 프리팹을 열 때
- `unity/character-affinity.md` — 캐릭터 친밀도 규약(누적값 하나·줄지 않음, 오르는 경로의 정본 — 튜토리얼의 시작값·올리기 포함, 저장은 CharacterOwnership이 오를 때마다, 복원은 이벤트 없이, 하트는 저장된 친밀도 기준). 친밀도 모듈·하트 지급·캐릭터 기록·상태 글자 스크립트를 열 때
- `unity/character-shadow.md` — 캐릭터 그림자 규약. `ShadowProjector`·캐릭터 프리팹을 열 때
- `unity/character-girl-form.md` — 소녀 그림을 변신할 때만 불러오는 규약(씬·프리팹은 소녀 그림을 직접 참조하지 않음, 클립 세트는 `Resources/GirlForms/`, 동물·소녀 아틀라스 분리, 재생되는 칸을 비우면 고양이가 보임·변신은 대기 동작으로 그림)과 변신 가능 반짝임. `VisualModule`·`TransformState`·`ReadyGlow`·캐릭터 프리팹·아틀라스 빌더·캐릭터 그림을 열 때
- `unity/character-state-machine.md` — 캐릭터 상태 전이 확정안. **캐릭터 행동 로직의 유일한 본.** Character 스크립트·캐릭터 프리팹·Animator 자산을 열 때
- `unity/interaction-hit.md` — 월드 오브젝트의 마우스 판정 규약(판정은 그림 외곽선에서, 콜라이더와 픽셀 검사의 역할 분담, 콜라이더 위치, 캐릭터 그림을 아틀라스로 묶는 이유와 갱신 메뉴, 구름 연출 — 그림만 둥둥·판정은 offset으로 따라감·활성은 뒤의 빛 테두리·수치는 컴포넌트에, 구름 호버는 콜라이더만). Interaction 스크립트·`CloudController`·`CloudVisual`·캐릭터·구름 프리팹·캐릭터 그림 임포트 설정·`CharacterAtlasBuilder`를 열 때
- `unity/background.md` — 배경 규약(아트 프리팹을 그대로 씀, 그림 아래 끝을 뷰포트 아래 변에, 뷰포트 밖은 마스크로 자름, "항상 위"가 꺼져 있을 때만 배경이 클릭을 받음·아트 프리팹에는 콜라이더 금지, 설정에서 파티클 끄기). 배경 스크립트·`Background.prefab`·배경 프리팹·배경 아트를 열 때
- `unity/viewport-coordinates.md` — 월드 좌표 단위 규약(베이스 공간 px = 마스터 캔버스 기준 px, 폭 기준 배율, 월드 PPU 상수 100·앵커 불변, 저장 단위, 방 가운데 — 배경·장식의 가로 기준으로 뷰포트를 통째로 옮길 때만 따라감). 뷰포트·배경·장식 스크립트를 열 때
- `unity/decoration-placement.md` — 장식 배치 모드(설치·이동·회수·제거)의 공통 골격, 고르기 판정, 설치 가능 판정과 색, 소품을 가구 위에 올리기(역할·윗면 높이·관계 저장), 앞뒤 순서, 구매 시점과 저장, 회수 순번, 수량 팝업, 이동·회수·제거 모드의 패널 예외, 장식에 콜라이더를 달지 않는 이유, 장식 그림을 아틀라스로 묶는 이유와 갱신 메뉴, 인벤토리 갱신 시점, 상점 장식 칸의 그림 크기, 자유 배치(배치 종류·지면 위 높이·분류의 정본인 기획자 리스트). 상점·인벤토리·장식 스크립트, 장식 프리팹, 장식 상품 에셋·상품 생성 메뉴를 열 때
- `unity/audio.md` — 오디오 규약(음원은 Assets에·StreamingAssets 아님, `Assets/Audio/BGM/`의 Streaming 프리셋, 곡 목록 `BgmCatalog`가 드롭다운 이름·순서의 정본, 믹서 구성, 볼륨만 손 뗄 때 저장하는 이유, 효과음 — `Assets/Audio/SFX/`의 기본 임포트·`SfxPlayer` 한 곳·`ButtonClickSfx`와 달지 않는 버튼·확정음은 결과를 아는 코드가·월드 효과음의 조건). 오디오 폴더·오디오 스크립트·설정 스크립트·Preset Manager 설정·`ButtonClickSfx`·`SfxPlayer` 프리팹을 열 때
- `unity/settings.md` — 유저 설정 규약(값의 주인은 SettingsManager 하나·적용하는 쪽은 그것만 구독, 바뀐 값만 다시 건다, 기본값을 바꿀 때는 저장 키 이름도 바꾼다, OS 설정은 Gameplay 적용자가 Platform을 부른다). 설정 매니저·저장 형식·설정 UI 스크립트·설정 패널 프리팹·시작 프로그램 등록 코드를 열 때
- `unity/tutorial.md` — 첫 실행 튜토리얼 규약(기존 시스템은 입구로만, 첫 실행 판정과 옛 플레이어 보호, 배선 누락과 진행 중 실패의 다른 처리, 튜토리얼 치즈는 치즈의 배리언트·대응표 밖, 안내 그림은 콜라이더 없는 월드 자식, 월드 딤과 메뉴 바 딤, 대사창·전면 클릭 판, 튜토리얼 패널은 글자만 살아 있는 고정 안내판, 초기화 뒤 다음 실행에 시작). 튜토리얼 스크립트·튜토리얼 프리팹을 열 때
- `unity/localization.md` — 다중 언어 규약(지원 언어 5개와 BCP 47 태그 저장, 번역 원본은 구글 시트 `Cozy_Localization`, 키 기반 문자열·변수 이름 규칙, 글자 설정 — 폰트별 배율·자간·행간 기본값과 stringID별 예외·안 맞을 때 고치는 순서, 번역 대상 범위, 미지원 언어 안내). UI·Contents 스크립트, 설정 스크립트, UI 패널 프리팹, 폰트와 그 라이선스 파일, 폰트 줄이는 도구(`Tool/FontSubset`)를 열 때

---

## 5. 절대 건드리지 말 것

**Unity가 자동 생성하는 캐시** — `Project_Cozy/Library/`, `Project_Cozy/Temp/`, `Project_Cozy/Logs/`, `Project_Cozy/obj/`, `Project_Cozy/Build(s)/`, `Project_Cozy/UserSettings/`. 읽지도 수정하지도 않습니다.

**커밋되면 안 되는 것** — `.gitignore`에 들어 있지만 실수하면 큰 문제가 되는 둘입니다.

- `.env`, `.env.*` — Figma 액세스 토큰 등 개인 키가 들어 있습니다.
- `Tool/CCLCozyGameTool/GameData/` — 미공개 콘텐츠 데이터입니다. `.gitignore`가 "Never commit this"로 표시해 둔 곳입니다.
