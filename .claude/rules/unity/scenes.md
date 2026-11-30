---
paths:
  - "**/*.unity"
---

# Unity 씬(.unity) 작업 규칙

## 머지 충돌 주의

`.unity` 파일은 텍스트(YAML)지만 Unity 내부 ID와 순서가 엮여 있어 **두 사람이 동시에 만지면 머지가 거의 항상 깨진다.**

- 씬은 사용자가 Unity에서 고치고, Claude는 바꿀 값만 안내한다. 이유와 예외 없는 범위는 [asset-editing.md](asset-editing.md)가 정본이다.

## override를 씬에 남기지 않는다

프리팹 인스턴스의 값을 씬에서 고치면 그 override가 `.unity`에 눌러앉아, 프리팹으로 뺀 효과를 깎는다. 씬을 얇게 유지하려는 이유는 루트 [AI_INSTRUCTIONS.md](../../../AI_INSTRUCTIONS.md) §2에 있다.

- 앵커·크기·색처럼 프리팹 전체에 적용되어야 하는 값은 **프리팹을 열어서** 고친다.
- 씬에서 프리팹 인스턴스를 손봤다면, 커밋 전에 그게 정말 이 인스턴스만의 값인지 확인한다.

### 인스턴스 루트의 RectTransform 값은 표시 없이 프리팹을 이긴다

프리팹 인스턴스 **루트**의 RectTransform 값(크기·위치·앵커·피벗)은 씬에 기록되면 프리팹 값을 이깁니다. 그런데 Unity는 이 값들을 override로 치지 않아서, 인스펙터에 굵게 보이지 않고 Overrides 창에도 나오지 않으며 Revert로 지워지지 않습니다. 인스턴스를 지우고 다시 놓아도 놓는 순간 다시 기록될 수 있고, 손대지 않았는데 프리팹에 없는 위치 값이 들어온 적도 있습니다.

- **인스턴스를 놓은 뒤 루트 값이 프리팹과 같은지 확인합니다.** 다르면 인스펙터에서 프리팹 값으로 맞춥니다.
- **프리팹에서 루트 값을 바꿀 때는, 그 프리팹의 씬 인스턴스 루트 값도 같은 값으로 맞춥니다.** 씬 쪽은 사용자가 Unity에서 맞춥니다([asset-editing.md](asset-editing.md) 3등급). 프리팹만 고치면 디스크에서는 성공해도 화면은 그대로입니다.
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
