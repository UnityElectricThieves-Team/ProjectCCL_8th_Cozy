# PerformanceSetting/

런타임 성능·표시 정책.

## 책임

- 프레임 레이트, 뷰포트 등 *프로그램 전체*에 적용되는 정책 컴포넌트.
- 매 프레임 할당 금지를 컴파일 때 지키게 하는 할당 검사 표식(`[PerformanceSensitive]` 속성). 컴포넌트가 아니다.
- 데스크톱 펫이 다른 프로그램과 *공존*해야 한다는 제약에서 출발 — 백그라운드 시 점유 낮추기 등 [README.md](../../../../README.md) §3 가이드의 실현.
- 게임 로직과 무관. *정책*과 *인프라*를 분리한다. Platform/은 OS 기능을 *어떻게* 수행할지, PerformanceSetting/은 *무엇을* 적용할지 결정한다. 신규 P/Invoke는 반드시 `Platform/`에 둔다.

## 현재 들어 있는 것

- `PerformanceSettings.cs` — VSync OFF + 포커스 상태에 따라 `Application.targetFrameRate`를 foreground / background(기본 60/30)로 전환. `OnApplicationFocus`에 hook해 즉시 반응하고, 창이 앞에 있는지(`Platform/`의 `GameForeground`)를 짧은 간격으로도 다시 묻는다 — 한 번도 앞에 나온 적 없는 창은 포커스 이벤트만으로 알 수 없다. GameScene의 Systems 아래에 프리팹으로 둔다 — 씬에 없으면 오류 없이 모니터 주사율대로 돌아서 빠진 것을 알아채기 어렵다.
- `Viewport/ViewportScreenSettings.cs` — "화면 설정" 정책. 정적 창(작업 영역 고정), 뷰포트 편집과 미저장 상태를 관리한다. 작업 영역이 바뀌어도(해상도·작업표시줄·모니터) 저절로 맞추지 않고, 설정 그래픽 탭의 "화면 다시 맞추기" 버튼이 `ReadjustWindow`를 부를 때 다시 맞춘다. 창을 놓을 모니터는 설정에서 고른 모니터의 작업 영역을 `SetTargetWorkArea`로 받는다(넣는 쪽은 `Gameplay/MonitorApplier`). 받은 적이 없으면 창이 지금 있는 모니터를 읽는다. **베이스 공간 단위의 소유자** — 작업 영역을 마스터 캔버스 기준 px로 바꾸는 계산(`RefreshBaseSpace`)과 마스터 캔버스 폭 상수가 여기 있다. 전체 크기(줌)도 여기서 받아(`SetZoom`) 카메라가 비추는 보이는 영역(`VisibleRect`)을 줄인다 — 좌표계는 그대로다. 사용자가 고른 뷰포트와 보이는 영역 안으로 맞춰 적용한 뷰포트(`Viewport`)를 따로 든다. 배경·장식의 가로 기준인 **방 가운데**(`RoomCenterX`)도 여기서 든다 — 뷰포트를 통째로 옮길 때만 따라가고, 뷰포트 저장 파일(`ViewportFileFormat` 버전 2)에 함께 들어간다. 규약은 [.claude/rules/unity/viewport-coordinates.md](../../../../.claude/rules/unity/viewport-coordinates.md).
- `Viewport/BaseSpaceCameraFitter.cs` — px→월드 환산(마스터 캔버스 우하단 앵커 + PPU)의 소유자. `Frame()`으로 카메라를 지정 픽셀 영역에 프레이밍하고, `BaseRectToWorld()`로 베이스 공간 px rect를 월드 Rect로 변환한다(뷰포트 안팎 판정용). 가로 위치 하나는 `BaseXToWorldX()`/`WorldXToBaseX()` 짝으로 오간다(방 가운데를 월드로, 들고 다니는 장식의 역변환). 식은 px 단위를 모른다 — 단위는 위의 `ViewportScreenSettings`가 정한다.
  편집은 설정 그래픽 탭의 화면 크기 [조정]으로 들어가고, 편집 화면의 [완료]·ESC(`UI/ViewportEditOverlay`)로 나온다. 나오면 화면에는 적용하되 저장하지 않고 **미저장 뷰포트**로 들고 있다가, 그래픽 탭의 [저장]이 파일에 남기고 미저장 확인이 버려 저장한 뷰포트로 되돌린다(`EndEditKeepPreview`/`Commit`/`DiscardPendingViewport`). `Commit`은 줌만 바꿔 저장해도 `Committed`를 울려 화면 밖 장식을 회수하게 하고, 미저장 확인에서 버릴 때도 울린다(줌만 미저장이어도). 끄는 동안의 프리뷰(`PreviewChanged`)는 배경·장식만 듣는다. 편집을 열어 둔 채 패널로 돌아가지 않는 것은, 편집 중에 거는 클릭 통과 정지 때문에 그동안 바탕화면 전체가 클릭을 받지 않기 때문이다.
- `Viewport/ViewportEditHandles.cs` — 편집 중 뷰포트 이동·8방향 크기 조절 UI. 통째로 옮길 때는 `MovePreviewViewport`, 크기를 바꿀 때는 `SetPreviewViewport`를 부른다(방 가운데가 옮기기에만 따라가야 해서 — viewport-coordinates.md). 번역할 글자와 버튼은 그리지 않는다(위 오버레이 몫). 화면 좌표는 보이는 영역 기준으로 환산한다(줌이면 원점이 0이 아님).
- `Viewport/WindowMoveResizeGuide.cs` — 평시 창 이동 그립과 리사이즈 영역의 시각 안내.
- `PerformanceSensitiveAttribute.cs` — 할당 검사 분석기가 찾는 속성. 패키지 원본을 그대로 옮겼고, 이 프로젝트에서 유일하게 namespace(`Roslyn.Utilities`)를 쓴다. 쓰는 법과 이유는 [csharp.md](../../../../.claude/rules/unity/csharp.md)의 "분석기" 절.

## 컨벤션

- **정책 컴포넌트는 씬에 1개씩.** 매니저성 컴포넌트지만 싱글톤은 아님 — 뷰포트 정책(`ViewportScreenSettings`)을 어느 오브젝트에 두는지는 [scenes.md](../../../../.claude/rules/unity/scenes.md)의 "Systems에 두는 것". 다중 씬 전환이 생기면 `DontDestroyOnLoad` 또는 각 씬에 다시 두는 방식 중 결정.
- **월드 PPU는 `BaseSpaceCameraFitter`의 코드 상수 100이다.** 인스펙터로 바꿀 수 없다. 예전에는 옛 카메라 배치를 보존하려고 씬 값을 낮춰 두었는데, 그 배율로 월드 단위 값(발 정렬·중력·이동 속도·월드 글자·씬 위치)을 모두 환산해 100으로 옮겼다. 그림의 임포트 PPU도 전부 100이다. 규칙과 이유는 [viewport-coordinates.md](../../../../.claude/rules/unity/viewport-coordinates.md).
- **창 동작 정지는 자기 것만 걸고 푼다.** `ViewportScreenSettings`는 편집에 들어갈 때 자신을 소유자로 클릭 통과·리사이즈 정지를 걸고, 편집을 나갈 때와 `OnDisable`에서 자기 정지만 푼다. 다른 기능(장식 배치 등)이 같은 정지를 걸고 있어도 건드리지 않기 위해서다. 규칙의 정본은 [Platform/CLAUDE.md](../Platform/CLAUDE.md)의 "창 동작 정지" 항목.
- **편집 중에는 월드 입력도 잠근다.** `ViewportScreenSettings`는 같은 자리(편집 진입·이탈, `OnDisable`)에서 자신을 소유자로 `WorldInputLock`을 걸고 푼다. 편집 핸들(`ViewportEditHandles`)은 IMGUI로 그려 EventSystem에 잡히지 않아서, 캐릭터·구름의 "UI 위면 무시" 가드가 핸들을 못 본다. 잠그지 않으면 핸들을 잡는 클릭이 뒤의 캐릭터로 새어 쓰담·잡기가 일어날 수 있다. 잠금 규칙의 정본은 [Interaction/CLAUDE.md](../Interaction/CLAUDE.md).
- **이 폴더는 Win32를 직접 부르지 않는다.** OS 호출은 `Platform/`의 wrapper를 거친다. Editor 보호 규칙은 [.claude/rules/unity/platform.md](../../../../.claude/rules/unity/platform.md)에 있다.
- 그 외 네이밍 규칙은 [Scripts/CLAUDE.md](../CLAUDE.md) + [.claude/rules/unity/csharp.md](../../../../.claude/rules/unity/csharp.md) 참조.

## 추후 후보 (지금은 만들지 않음)

- 환경설정 UI에서 직접 fps 조절 — 현재 인스펙터 노출 필드를 외부 ScriptableObject로 빼고 UI 바인딩.
- Boss Key 모드 — README §3. 어디에 둘지(이 폴더 또는 `Gameplay/`)는 구현 시점에.
