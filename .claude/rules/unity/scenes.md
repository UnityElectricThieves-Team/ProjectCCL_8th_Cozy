---
paths:
  - "**/*.unity"
---

# Unity 씬(.unity) 작업 규칙

## 머지 충돌 주의

`.unity` 파일은 텍스트(YAML)지만 Unity 내부 ID와 순서가 엮여 있어 **두 사람이 동시에 만지면 머지가 거의 항상 깨진다.**

- 씬은 YAML을 손으로 고치지 않는다. Claude는 `unity` CLI로 열린 에디터 안에서만 고치고, 그 전에 씬에 저장 안 한 변경이 없는지 확인한다. 절차와 범위는 [asset-editing.md](asset-editing.md)가 정본이다.

## 루트에 두는 것

어느 루트와 오브젝트를 열지 이름만 보고 알 수 있게 하려는 규칙이다. 예전 루트 이름 `Gameplay`는 Scripts의 `Gameplay/` 폴더와 뜻이 달랐다. 루트에는 월드 그림(구름·배경)이 있었고, Gameplay 폴더의 스크립트(HeartSystem 등)는 Systems에 있었다.

- **Environment** — 카메라·조명. 그림이 아닌 월드 설정이다.
- **World** — 씬에 놓아 두는 월드 그림과 그 그림을 담는 층(배경·구름·장식 레이어).
- **Systems** — 상주하는 그림이 없는 씬 단일 시스템. 아래 "Systems에 두는 것" 절.
- **Platform** — Platform 계층(`Scripts/Platform/`)의 컴포넌트만 둔다.
- **UIRoot** — UI.
- **EventSystem** — 입력 이벤트.
- 실행 중에 만드는 캐릭터는 씬 루트에 생긴다 — 아래 "캐릭터는 씬에 두지 않는다" 절.
- **씬 루트와 Systems·Platform 아래에는 Transform 말고는 컴포넌트가 없고 자식도 없는 오브젝트를 두지 않는다.** 빈 오브젝트는 이름만 차지하고 아무 일도 하지 않는다.
- **Systems·Platform 아래의 그림 없는 오브젝트는 위치를 원점에 둔다.** 위치를 쓰지 않아서, 원점이 아닌 값은 뜻 없는 숫자로 diff와 인스펙터만 어지럽힌다. 시스템이 켜는 그림과 그 부모(Tutorial과 월드 딤)는 위치가 그림의 자리를 정하므로 대상이 아니다.

## Systems에 두는 것

이름만 보고 어느 오브젝트를 열지 알 수 있게 하려는 규칙이다. 예전에는 번역을 찾으려면 SettingsManager를, 볼륨을 찾으려면 BgmPlayer를 열어야 했다. 시스템을 프리팹으로 두는 이유는 루트 [AI_INSTRUCTIONS.md](../../../AI_INSTRUCTIONS.md) §2에 있다(병렬 작업, 테스트 씬에서 값 그대로 다시 쓰기).

- **게임 진행이나 화면 정책(뷰포트 등)을 맡는 씬 단일 시스템(상주하는 그림이 없는 것)은 Systems 아래에 프리팹 인스턴스로 둔다.** 시스템이 모드 중에만 켜는 그림(장식 배치의 고스트, 튜토리얼의 월드 딤)은 그 시스템 아래에 있어도 된다. 창·OS를 다루는 Platform 계층과 UI 계층(UIRoot의 UIManager 등)의 매니저는 이 규칙의 대상이 아니고, 각자 자기 루트에 둔다. UI 계층 스크립트라도 UIRoot 아래 오브젝트를 다루지 않는 씬 단일 시스템(GameCursor — 하드웨어 커서를 건다)은 Systems에 둔다. 예전에 창 오브젝트에 뷰포트 정책과 커서가 함께 붙어 있어, 오브젝트 이름만 보고는 그 안에 무엇이 있는지 알 수 없었다.
- **오브젝트 하나에 시스템 하나.** 오브젝트 이름은 주인 컴포넌트 이름을 쓴다. 그 주인을 돕는 컴포넌트(적용자, 같은 오브젝트에서 찾는 짝, 주인의 값을 저장이나 다른 시스템에 잇기만 하는 바인더)만 같은 오브젝트에 붙인다. 예: CharacterManager(+CharacterOwnership), BgmPlayer(+AudioSource), ViewportScreenSettings(+ViewportSaveBinder, ViewportLivingAreaBinder). 값을 받는 월드 그림 쪽에 붙은 바인더(BackgroundBinder·DecorationBinder)는 그 그림 프리팹에 두며 이 항목의 대상이 아니다. 이미 있는 프리팹의 이름은 바꾸지 않는다(`TutorialDirector`가 주인인 `Tutorial`) — 프리팹 이름과 규칙 파일의 `paths`가 그 이름에 기대고 있다.
- **설정 적용자는 SettingsManager 오브젝트에 둔다.** 적용자는 자기 데이터나 자기 출력 없이 SettingsManager의 값을 읽어 엔진·OS·믹서에 걸기만 하는 컴포넌트다. 설정을 따라가더라도 자기 데이터나 출력이 있는 서비스는 따로 둔다(LocalizationManager는 번역 표와 폰트를, BgmPlayer는 소리 출력을 가진다).
- **예외 — 그 오브젝트에 붙어 있어야 하는 것은 옮기지 않는다.**
  - 다른 컴포넌트가 같은 오브젝트·부모에서 찾는 것: SpawnPointManager는 구름(Cloud 프리팹)에 붙는다. 구름 쪽이 `GetComponent`·`GetComponentInParent`로 찾는다.
  - 적용 대상이 씬의 특정 오브젝트인 적용자: UIScaleApplier는 UIRoot에 붙는다. 대상이 UIRoot 아래 오브젝트라, SettingsManager 프리팹으로 옮기면 프리팹 경계를 넘는 참조가 된다.
  - 카메라를 맞추는 컴포넌트: BaseSpaceCameraFitter는 Main Camera에 붙는다(Camera를 요구한다).
- **프리팹 밖을 가리키는 참조는 비워 두고 스크립트가 타입으로 찾게 둔다.** 시스템이나 월드 그림을 프리팹으로 만들 때 씬 오브젝트나 다른 프리팹 인스턴스를 가리키는 참조가 여기에 든다. 프리팹 에셋은 씬을 가리킬 수 없고, 씬에서 이으면 override가 씬에 눌러앉기 때문이다. 비우기 전에 그 필드에 폴백이 있는지 스크립트를 열어 확인한다. 폴백이 없는 필드(TutorialDirector의 뷰포트 참조 등)는 씬 인스턴스 override로 잇고, 이 override는 정리 대상이 아니다. 끊겼을 때 무슨 일이 생기는지는 [tutorial.md](tutorial.md)의 "첫 실행 판정과 옛 플레이어 보호" 절에 있다.
- **컴포넌트를 다른 오브젝트로 옮기면 새 컴포넌트가 된다.** Unity에는 컴포넌트 이동이 없어서 새로 붙이고 값을 넣은 뒤 옛 것을 지우게 되고, fileID가 새로 생긴다. 옮기기 전에 씬과 프리팹에서 그 컴포넌트를 가리키는 참조를 찾는다. 싱글턴은 옛 것과 새 것이 함께 있는 상태로 Play하지 않는다 — 두 번째 인스턴스가 자기 오브젝트를 지우는 매니저가 있다.
- 같은 씬을 두 세션이 동시에 고치지 않는다. 씬은 한 번에 한 세션만 만진다([git.md](../git.md)의 워크트리 절).

## override를 씬에 남기지 않는다

프리팹 인스턴스의 값을 씬에서 고치면 그 override가 `.unity`에 눌러앉아, 프리팹으로 뺀 효과를 깎는다. 씬을 얇게 유지하려는 이유는 루트 [AI_INSTRUCTIONS.md](../../../AI_INSTRUCTIONS.md) §2에 있다.

- 앵커·크기·색처럼 프리팹 전체에 적용되어야 하는 값은 **프리팹을 열어서** 고친다.
- 씬에서 프리팹 인스턴스를 손봤다면, 커밋 전에 그게 정말 이 인스턴스만의 값인지 확인한다.
- 폴백이 없어 씬에서 잇는 참조 override는 정리 대상이 아니다 — "Systems에 두는 것" 절.

### 인스턴스 루트의 RectTransform 값은 표시 없이 프리팹을 이긴다

프리팹 인스턴스 **루트**의 RectTransform 값(크기·위치·앵커·피벗)은 씬에 기록되면 프리팹 값을 이깁니다. 그런데 Unity는 이 값들을 override로 치지 않아서, 인스펙터에 굵게 보이지 않고 Overrides 창에도 나오지 않으며 Revert로 지워지지 않습니다. 인스턴스를 지우고 다시 놓아도 놓는 순간 다시 기록될 수 있고, 손대지 않았는데 프리팹에 없는 위치 값이 들어온 적도 있습니다.

- **인스턴스를 놓은 뒤 루트 값이 프리팹과 같은지 확인합니다.** 다르면 인스펙터에서 프리팹 값으로 맞춥니다.
- **프리팹에서 루트 값을 바꿀 때는, 그 프리팹의 씬 인스턴스 루트 값도 같은 값으로 맞춥니다.** 씬 쪽은 CLI로 에디터 안에서 맞춥니다([asset-editing.md](asset-editing.md) 2등급). 프리팹만 고치면 디스크에서는 성공해도 화면은 그대로입니다.
- 자식 오브젝트에 기록되는 레이아웃 0값은 이것과 다른 이야기입니다. 그쪽은 레이아웃이 매번 다시 쓰는 값이라 신경 쓰지 않습니다([ui-panels.md](ui-panels.md)).

이유: "값은 프리팹에서 고친다"를 지켜도, 루트 값은 어긋났다는 표시가 없어서 알아볼 수 없습니다. 수량 팝업이 이렇게 씬에 남은 옛 크기로 굳어, 프리팹에서 줄여 둔 크기가 화면에 나오지 않은 적이 있습니다.

## UIRoot 아래 순서와 UI 입력 모듈

- **호버 말풍선 층(`HoverTooltip`)은 UIRoot의 맨 뒤 형제로 둡니다.** 형제 순서가 그리기 순서라, 맨 뒤여야 패널과 메뉴 바 앞에 그려집니다. UIRoot 아래에 새 오버레이를 더할 때는 이 층 앞에 넣습니다. 튜토리얼 오버레이는 MenuBar·Panels 뒤, 이 층 앞입니다 — 대사 장면의 전면 클릭 판이 메뉴 바와 패널을 덮어야 해서입니다([tutorial.md](tutorial.md)).
- **EventSystem의 `InputSystemUIInputModule`에서 Send Pointer Hover To Parent를 끄지 않습니다.** 말풍선은 항목 루트에 한 번만 붙이고, 자식(토글·이름 글자)에 올린 호버가 부모로 올라오는 것에 기댑니다. 끄면 설정 행 등에서 말풍선이 뜨지 않습니다.
- 패널 밖의 UI(메뉴 바 버튼 등)에 말풍선을 달 때도 [ui-panels.md](ui-panels.md)의 말풍선 절을 따릅니다. 메뉴 바는 `MenuBar.prefab`이므로 말풍선도 프리팹에서 답니다.
- **메뉴 바 버튼이 여는 패널 연결은 씬 인스턴스에 override로 남습니다.** 패널이 씬 오브젝트라 프리팹에 담을 수 없기 때문입니다. 이 override는 정리 대상이 아닙니다.

## 캐릭터는 씬에 두지 않는다

GameScene에 캐릭터 프리팹 인스턴스를 놓지 않는다. 어떤 캐릭터가 화면에 나오는지는 저장 기록이 정하고, `CharacterOwnership`이 시작할 때 스폰한다. 씬에 놓으면 저장과 무관하게 늘 나오고, 같은 캐릭터를 기록으로도 스폰해 두 마리가 된다. 이유와 나머지 규약은 [character-ownership.md](character-ownership.md).

## 새 씬 추가

- `Project_Cozy/Assets/Scenes/` 아래에 추가.
- Build Settings에 등록 필요 (`ProjectSettings/EditorBuildSettings.asset` 변경됨 — Git 충돌 주의).

## 커밋

- 씬 변경 커밋은 prefix `scene` 권장.
- 씬 변경 시 동반되는 `.meta` 파일도 함께 커밋. `.meta`만 빠지면 다른 사람 환경에서 GUID 재할당이 일어난다.
