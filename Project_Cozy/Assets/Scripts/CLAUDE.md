# Scripts/

게임 C# 코드. 레이어는 책임 단위로 나눈다. 아래 표의 참조 대상은 각 폴더가 *보통* 무엇에 기대는지를 적은 것이지 강제 규칙이 아니다 — 필요하면 반대 방향으로도 참조할 수 있다.

## 레이어

| 폴더 | 책임 | 주로 참조하는 대상 |
|---|---|---|
| `Platform/` | OS 의존 인프라 — borderless·Always-on-Top 창, 모니터 목록, 비포커스 키보드 훅, 시작 프로그램 등록, 관리자 권한 다시 실행·하나만 실행, Win32 / DwmApi 호출. 게임 로직을 모른다. | (없음) — 자세한 컨벤션은 [Platform/CLAUDE.md](Platform/CLAUDE.md) |
| `Interaction/` | 마우스 입력 라우팅 + 인터랙터블 인터페이스 계약. 게임 객체가 `IHoverable` / `IClickable` / `IRightClickable` / `IShiftRightClickable`을 구현하면 매니저가 자동 라우팅. | `Platform/`(드래그 중 창 클릭 통과 정지) — 자세한 컨벤션은 [Interaction/CLAUDE.md](Interaction/CLAUDE.md) |
| `PerformanceSetting/` | 프레임 레이트·뷰포트 등 런타임 *정책*. OS 조작은 `Platform/`에 위임. 매 프레임 할당 금지를 컴파일 때 지키게 하는 할당 검사 표식(컴파일 때만 쓰는 속성)도 여기 있다. | `Platform/`, `Interaction/`(월드 입력 잠금) — 자세한 컨벤션은 [PerformanceSetting/CLAUDE.md](PerformanceSetting/CLAUDE.md) |
| `Animation/` | 스프라이트 애니메이션 등 순수 표현 컴포넌트. 게임 로직·OS를 모른다. | (없음) |
| `Character/` | 캐릭터 단일 개체의 자율 거동·친밀도·시각. `BaseCharacterController` 단일 컴포넌트 + nested module(`StateModule`/`VisualModule`/`AffinityModule`/`ScaleModule`). | `Interaction/`, `Animation/`, `Platform/Input/`, `Gameplay/`(`GameBalance`의 수치, `SfxPlayer`의 효과음, `WorldEffectPlayer`의 연출) — 자세한 컨벤션은 [Character/CLAUDE.md](Character/CLAUDE.md) |
| `Gameplay/` | 게임 로직. `Platform/`의 인프라를 *소비*한다 (변신 등은 채워지는 중, 구름은 누르면 다음 캐릭터를 해금한다). 하트·스폰 기운처럼 씬에 하나만 두는 시스템이 여기 산다. 캐릭터 보유·배치 기록은 Contents가 아니라 여기의 `CharacterOwnership`이 저장한다 — 기록대로 캐릭터를 등장시키는 주체라서다. | `Platform/`, `Animation/`, `Interaction/`, `PerformanceSetting/`(뷰포트·좌표 환산 — 배경·장식 배치), `Character/`(캐릭터를 만들고 숨기고 다시 보인다), `UI/`(튜토리얼이 대사창·패널·안내 팝업을 부른다 — 게임 진행을 쥐는 쪽이라 Gameplay에 둔 교차) |
| `Contents/` | 상점·도감 같은 *콘텐츠* 시스템. 무엇을 가졌고 무엇을 쓰는 중인지를 들고 파일에 기록한다. 정의(ScriptableObject·JSON)와 상태(저장 파일)를 분리한다. | `Platform/Data/`, `Gameplay/`, `PerformanceSetting/`(뷰포트 저장 시 장식 회수) |
| `UI/` | HUD·메뉴 표시. TextMeshPro 사용. | 하위 레이어 자유 참조 (`Gameplay/`·`Character/`·`Interaction/`·`PerformanceSetting/`·`Platform/` 등) — UI는 최상위 표현층이라 하위를 향한 참조에 제한을 두지 않는다. 설정 UI가 창·뷰포트 정책(`PerformanceSetting/`의 `ViewportScreenSettings` 등)을 직접 제어하는 교차가 잦기 때문. |
| `Examples/` | 기능 확인용 하니스. 본편 동작에 필요한 것을 여기 두지 않는다. | 자유 |

> 새 시스템이 구현되면 이 표에 위치를 같이 적는다.

## 폴더별 진입점

전체 파일 목록은 폴더를 직접 보면 된다. 여기에는 **어디서부터 읽어야 하는지**만 적는다.

| 폴더 | 여기서 시작 |
|---|---|
| `Platform/Window/` | `Core/WindowManager.cs` — HWND·WndProc의 단일 소유자. DWM 투명화, 클릭 통과, 창 영역 적용, 핫존 수치가 전부 여기 있다 |
| `Platform/Input/` | `GlobalKeyInput.cs` — 포커스 무관 키 입력. OutFocus 전용은 `OutFocusKeyHook`/`OutFocusMouseHook`(둘 다 static 이벤트로 방송). 무입력 판정은 마지막 입력 시각만 드는 `UserInputClock` |
| `Platform/Data/` | `GameDataPaths.cs`(모든 저장 경로의 중앙 레지스트리) → `UserDataSaveIO.cs`(유저 데이터 단일 진입점) → `GameDataIO.cs`(직렬화·원자적 쓰기) |
| `Interaction/` | `InteractionInterfaces.cs`(4개 계약) → `InputInteractionManager.cs`(라우팅), `WorldInputLock.cs`(월드 마우스 입력 공용 잠금) |
| `PerformanceSetting/Viewport/` | `ViewportScreenSettings.cs`(뷰포트 정책 + 베이스 공간 단위의 소유자) + `BaseSpaceCameraFitter.cs`(px→월드 환산 — 앵커·PPU의 소유자) |
| `Animation/` | `SpriteAnimator.cs`(프레임 순환), `CloudVisual.cs`(구름 그림의 둥둥과 활성 반짝임 — 판정은 `Interaction/SpritePhysicsShapeSync`가 따라간다), `ShadowProjector.cs`(캐릭터 아래 바닥을 향해 판정해 그림자를 놓고, 멀어질수록 폭을 줄인다) |
| `Character/` | `BaseCharacterController.cs` → `CharacterState.cs`(통합 enum) → `Modules/`, `States/` |
| `Gameplay/` | `CharacterManager.cs`(지금 화면에서 살아 움직이는 캐릭터 — 살아있는 목록·화면에 나온 캐릭터의 동시 상한·스폰 단일 지점) ↔ `CharacterOwnership.cs`(어떤 캐릭터를 가졌고 누가 나와 있어야 하는가 — 캐릭터별 기록을 즉시 저장한다. 뷰포트가 처음 확정되면 보유한 캐릭터를 모두 만들고 배치되지 않은 것은 숨긴다. 도감의 귀환·소환도 여기서 한다. 테스트용 해금은 컴포넌트 우클릭 메뉴 "테스트: 모든 캐릭터 해금". 씬에 놓인 캐릭터는 CharacterManager가 등록만 한다), `GameBalance.cs`(밸런스 수치 — 출시 값과 테스트 값 두 벌, 에디터·Development Build는 테스트 값), `HeartSystem.cs`(하트 재화), `AffinityHeartReward.cs`(친밀도가 오른 만큼 하트 지급 — 기준은 저장된 친밀도), `SpawnPointManager.cs`(스폰 기운), `Background/BackgroundStage.cs`(배경 프리팹을 그대로 뷰포트 아래 변·방 가운데에 깔고, 뷰포트 밖은 마스크로 자른다. Draw Mode가 Tiled인 층은 타일 장수를, Sliced인 층은 가로를 뷰포트에 맞춰 늘 뷰포트를 덮게 한다. 설정의 파티클 효과를 건다), `Decoration/DecorationLayer.cs`(화면에 놓인 장식을 방 가운데·지면에서 잰 자리에 그린다(배경과 같은 기준) — 상점을 모른다. 배치 모드의 호버 강조·숨김·앞으로 당기기를 소유한다), `Decoration/DecorationPlacementController.cs`(장식 배치 모드(설치·이동·회수·제거) — 고르기·고스트·판정·확정/취소, 소품을 가구 위에 올리는 자리 계산은 `Decoration/DecorationSupportSnap.cs`, 시작·종료를 모드 값과 함께 이벤트로 알린다), `LocalizationManager.cs`(번역 — stringID로 텍스트에 현재 언어의 문장·폰트·글자 설정을 넣는다. 화면 코드는 이것만 부른다. JSON의 모양은 `LocalizationTable.cs`만, 크기·자간·행간 계산은 `LocalizationTextStyler.cs`만 안다. 프리팹 고정 문구는 `UI/LocalizedText.cs`가 붙어 받아 간다), `Audio/AudioVolumeApplier.cs`(설정의 볼륨·음소거를 믹서에 건다), `Audio/BgmPlayer.cs`(설정에서 고른 배경음악을 튼다 — 곡 목록은 `Audio/BgmCatalog.cs`), `Audio/SfxPlayer.cs`(효과음을 내는 유일한 곳 — 부르는 쪽은 `SfxPlayer.Play(SfxCue)`), `WorldEffectPlayer.cs`(월드에 한 번 터지는 연출('펑', 튜토리얼 별)을 내는 유일한 곳 — 부르는 쪽은 `WorldEffectPlayer.Play(WorldEffect, 자리)`), `DesktopIntegrationApplier.cs`(설정의 항상 위·자동 실행·관리자 모드를 `Platform/`의 창·시작 프로그램 등록·관리자 권한 다시 실행에 건다), `WorldZoomApplier.cs`(설정의 전체 크기를 `PerformanceSetting/`의 뷰포트 정책에 건다), `MonitorApplier.cs`(설정에서 고른 모니터를 찾아 그 작업 영역을 뷰포트 정책에 건다 — 모니터 목록은 `Platform/Display/MonitorList`), `Tutorial/TutorialDirector.cs`(첫 실행 튜토리얼의 장면 진행과 끝냈는지 저장 — 기존 시스템은 각 주인이 연 입구로만 다룬다. 월드 안내 그림은 `Tutorial/TutorialClickHint.cs`) |
| `Contents/` | `ShopSystem/ShopCatalog.cs`(모든 상품 목록 에셋 — 장식·배경 시스템이 이것 하나를 읽는다. 아트 폴더에서 상품을 한꺼번에 만드는 메뉴는 `Editor/ShopItemGenerator.cs`의 "Cozy/Shop/아트 폴더에서 상품 만들기"), `ShopSystem/ShopSystem.cs`(장식 소유 — 가진 개수(제거하면 준다)·화면에 놓인 목록·회수 순번) → `ShopSystem/DecorationBinder.cs`(놓인 목록을 `Gameplay/Decoration/DecorationLayer`에 잇는다 — 상품 종류에 따라 높이를 정리한다(바닥이면 0, 가구 위 소품이면 가구에서 구한다). 옛 파일의 절대 가로 위치를 처음 한 번 방 가운데 기준으로 바꾸게 한다), `ShopSystem/BackgroundSystem.cs`(배경 소유 + 활성 1개) → `ShopSystem/BackgroundBinder.cs`(활성 배경을 `Gameplay/Background/BackgroundStage`에 잇는다), `GameProgressReset.cs`(설정의 [게임 초기화] — 진행을 저장하는 시스템마다 `ResetProgress`를 부른다), `CollectionSystem/Model/CollectionData.cs`(도감 정의 — WPF 툴이 내보낸 암호화 `collection.dat`. 항목의 `CharacterId`로 `Gameplay/CharacterOwnership`의 해금·친밀도 기록과 잇는다) |
| `UI/` | `UIManager.cs`(열린 패널 스택 + ESC, 장식 배치 모드·뷰포트 편집 중 패널 잠시 숨김 — 이동·회수·제거 모드는 표시된 패널을 남긴다, 닫기 가로채기·모달) → `UIPanel.cs`(패널 공통 동작 — 열림과 잠시 숨김을 따로 든다), `ConfirmPopup.cs`(공용 확인/취소 팝업 — 씬에 하나, `Instance`로 부른다. 대답이 필요 없는 안내는 `ShowNotice`), `CountPopup.cs`(몇 개인지 묻는 공용 팝업 — 인벤토리 장식 제거), `CreditsPanel.cs`(크레딧 창 — 씬에 하나, 설정의 [크레딧]이 연다), `VersionLabel.cs`(옵션 창 맨 아래의 게임 버전 글자), `GameCursor.cs`(게임의 마우스 커서를 화면 배율로 줄여 하드웨어 커서로 건다), `PlacementGuide.cs`(배치 모드 커서·모드별 안내 라벨), `InventoryModeController.cs`(인벤토리 [이동]/[회수]/[제거] — 모드에 들어가고, 고른 장식을 `ShopSystem`에 넘긴다), `ViewportEditOverlay.cs`(뷰포트 편집 화면의 안내 문구와 [완료] 버튼), `UIScaleApplier.cs`(설정의 UI 크기를 패널 부모·메뉴 바·말풍선 층 배율로 건다), `CountLabel.cs`(구름·캐릭터 위의 수치 — 설정의 표시 방식을 따른다. 튜토리얼 동안은 정적 `Suppressed`로 모두 숨는다), `TutorialOverlay.cs`(튜토리얼 대사창·전면 클릭 판·메뉴 바 딤 — 지휘자가 아는 유일한 UI), `MarqueeText.cs`(칸보다 긴 글자를 흘린다), `HoverTooltip.cs`(호버 말풍선 — 씬에 하나 두고, 항목에는 키만 든 `HoverTooltipSource`를 붙인다), `ButtonClickSfx.cs`(버튼에 붙여 클릭음을 낸다 — 달지 않는 버튼의 기준은 [audio.md](../../../.claude/rules/unity/audio.md)) |

## 사용 금지 · 제거 대기

새 코드에서 쓰면 안 되는 것들. 이름만 보면 멀쩡해 보여서 실수하기 쉽다.

- `Animation/SpriteAnimator.cs` — **캐릭터 외 사용처 전용**(달 등). `BaseCharacterController` 시스템은 `VisualModule`을 쓴다.
- `Platform/Data/SaveScheduler.cs` — 인프라만 있고 **고객이 0명이다.** `IPeriodicSaveable` 구현체도, 씬 배치도 없다. 여기 등록하면 조용히 저장이 안 된다. 새 저장은 `HeartSystem`/`ShopSystem` 골격(값이 바뀔 때 즉시 저장)을 따른다. 예외는 셋이다. 슬라이더처럼 매 프레임 값이 오는 볼륨은 손 뗄 때 저장하고([audio.md](../../../.claude/rules/unity/audio.md)), 설정 그래픽 탭은 [저장]을 누를 때 저장한다([settings.md](../../../.claude/rules/unity/settings.md)). 입력마다 오르는 스폰 기운은 `SpawnPointManager`가 몇 초마다, 그리고 끝날 때 저장한다.

## 컨벤션

- **Namespace 미사용** (글로벌 namespace 유지) — Platform/ 등 모든 폴더 동일. 예외는 `PerformanceSetting/PerformanceSensitiveAttribute.cs` 하나다(분석기가 namespace까지 이름으로 찾는다 — [csharp.md](../../../.claude/rules/unity/csharp.md)의 "분석기" 절).
- **외부 참조는 인스펙터 (`[SerializeField] private`)** 또는 같은 GameObject의 `GetComponent`(Awake 1회 캐싱). 매 프레임 또는 빈번한 `Find` / `FindObjectOfType` 금지. *씬 단일 인스턴스라 가져와서 메서드를 호출하는* 컴포넌트는 Singleton `Instance` 패턴 사용(예: `HeartSystem`). *입력을 방송만 하는 소스*는 참조 대신 **static 이벤트**를 노출해 소비자가 구독한다(예: `OutFocusKeyHook.KeyPressed`). 씬에 프리팹으로 두는 것(시스템·월드 그림)이 프리팹 밖(씬 오브젝트·다른 프리팹 인스턴스)을 가리키는 참조는 예외다 — 인스펙터 칸을 비워 두고, 매 프레임이 아니라 한 번 타입으로 찾아 둔다. 이유와 폴백이 없는 옛 필드의 처리는 [scenes.md](../../../.claude/rules/unity/scenes.md)의 "Systems에 두는 것" 절.
- **상호작용은 인터페이스로만.** 게임 객체는 `Interaction/`의 인터페이스를 구현하고 매니저로의 직접 의존은 두지 않는다.
- 그 외 네이밍·MonoBehaviour·성능 원칙은 [.claude/rules/unity/csharp.md](../../../.claude/rules/unity/csharp.md) 참조.
