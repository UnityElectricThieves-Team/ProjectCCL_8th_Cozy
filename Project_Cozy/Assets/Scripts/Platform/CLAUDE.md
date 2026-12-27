# Platform/

OS 의존 코드 격리 레이어.
Always-on-Top, borderless + resize, 클릭 투과, 비포커스 키/마우스 입력 등
**게임 로직과는 무관하지만 데스크톱 펫이라서 필요한** 시스템 통합 코드를 여기에 모은다.

## 책임

- Win32 / WinAPI / DwmApi 등 OS 호출은 **모두 이 폴더 안에서만**. 게임 로직(구름 클릭, 친밀도, 변신 등)은 P/Invoke 직접 호출 금지.
- Steam SDK 같은 외부 서비스는 여기 두지 않는다 — OS가 아닌 서비스이므로 별도 모듈로 분리. (구체 폴더 위치는 결정 시점에.)

## 하위 폴더

### Window/
Windows 창의 외형, 입력 통과, 이동·리사이즈를 관리한다.

- `Core/WindowManager.cs` — HWND와 WndProc의 단일 소유자. 사용 조건: 한 실행에서 하나만, 한 번만 만든다(동시에 둘 두거나 씬을 다시 불러 새로 만들지 않는다) — 창 프로시저 칸이 static이고 설치할 때마다 새 델리게이트를 만든다. DWM 투명화, Topmost, 클릭 통과, 영역 적용, 창의 왼쪽 위 1픽셀 자르기(이유는 platform.md)를 담당. PC 종료·로그오프도 여기서 static 이벤트 `SessionEnding`으로 알린다(미뤄 둔 저장을 바로 쓰는 용도). 그래서 창 프로시저는 늘 설치하고, 창 크기·이동 처리는 `_resizable`이 켜졌을 때만 한다. Topmost는 유저 설정이 정한다 — 게임 쪽 적용자(`Gameplay/DesktopIntegrationApplier`)가 `SetTopmost`로 걸고, 인스펙터 값은 그 전까지의 부팅 기본값이다
- `Core/GameForeground.cs` — 게임 창이 지금 앞에 있는지(`IsInFront`). OutFocus 훅과 프레임 정책이 함께 쓴다. `Application.isFocused`만 보면 안 되는 이유는 [platform.md](../../../../.claude/rules/unity/platform.md)
- `Input/WindowsCursorToUnityScreen.cs` — 클릭 통과 중에도 OS 커서를 Unity 화면 좌표로 제공
- `HitTesting/HitTestCalculator.cs` — 마우스 좌표 → `ResizeHitZone` 판정 (순수 C#, EditMode 테스트 가능)
- `HitTesting/ResizeHitZone.cs` — Caption 이동 + 8방향 리사이즈 판정값과 Win32 NCHITTEST 매핑
- `Registry/`와 `Editor/` — 선택적 서비스 등록 데이터와 편집 도구. 현행 핵심 부팅 경로에서는 미사용

### Startup/
Windows 로그인 시 자동 실행. 두 경로 중 어느 쪽을 쓸지는 게임 쪽 적용자(`Gameplay/DesktopIntegrationApplier`)가 관리자 모드를 보고 정한다.

- `StartupRegistration.cs` — 현재 사용자의 시작 프로그램 레지스트리(HKCU\…\Run)에 실행 파일 경로를 등록·해제하는 static 클래스. 이 경로로 띄운 프로그램은 관리자 권한을 받지 못한다. `Window/Registry/`(서비스 등록 데이터)와 이름이 비슷하지만 Windows 레지스트리와는 무관한 다른 것이다
- `ElevatedStartupTask.cs` — 로그인 때 관리자 권한으로 띄우는 작업 스케줄러 작업을 schtasks.exe로 등록·해제하는 static 클래스. 등록하려면 관리자 권한이 필요하다. schtasks가 느려서 백그라운드에서 부른 순서대로 돈다

### Process/
이 프로세스의 권한과 실행 개수.

- `ProcessElevation.cs` — 관리자 권한으로 도는지(`IsElevated`) 알려 주고, 관리자 권한으로 다시 실행한다(`RelaunchElevated`, UAC 창). 다시 실행한 뒤 지금 실행을 끝내는 것은 부른 쪽이 한다. 에디터에서는 권한을 늘 false로 보고 다시 실행하지 않는다
- `SingleInstanceGuard.cs` — 첫 씬을 불러오기 전에 이름 붙은 뮤텍스를 잡아 게임이 하나만 돌게 한다. 둘째 실행은 저장 파일을 읽기 전에 바로 끝난다. 관리자 권한으로 다시 실행한 프로세스는 옛 프로세스가 끝날 때까지 기다린다

### Display/
모니터 목록.

- `MonitorList.cs` — 연결된 모니터(장치 이름·모니터 rect·작업 영역·주 모니터 여부)를 `EnumDisplayMonitors`로 읽는 static 클래스. 주 모니터가 0번이고 나머지는 위치 순서다. 언제 부를지·어느 모니터를 쓸지는 모른다(게임 쪽 적용자 `Gameplay/MonitorApplier`). 에디터에서는 지금 화면 하나만 돌려준다. 열거는 드롭다운을 만들 때와 다시 맞출 때만 하고 상주 확인은 하지 않는다. 실행 중 모니터 분리·재연결 감지(`WM_DISPLAYCHANGE` 등)는 일부러 두지 않았다(`Docs/Development/MultiMonitorPreparation.md` D9)

### Input/
포커스 상태와 무관한 입력 수집.

- `GlobalKeyInput.cs` — 전역 키 입력 소스. `WH_KEYBOARD_LL` + `InputSystem.onAnyButtonPress`를 단일 이벤트 `KeyPressed(Key)`로 추상화 — 포커스 유무에 따라 두 OS 경로가 상호 배타적으로 fire하지만 소비자는 그 차이를 모름. LL 훅 경로는 keydown마다 보고한다(**자동 반복 포함** — 누른 순간만 알린다는 platform.md 약속을 아직 따르지 않음). 모디파이어/조합키/keyup 미지원(필요 시 KeyEvent 형태로 확장). (이전 명칭: `GlobalKeyboardHook` — `[MovedFrom]`으로 prefab 호환) 사용 조건: 콜백 보관 칸이 static이다 — 동시에 켜진 인스턴스를 둘 이상 두지 않는다(소비자마다 붙이지 않는다).
- `OutFocusKeyHook.cs` — 게임 창이 포커스를 잃은 상태에서 들어오는 키 입력만 **static 이벤트** `KeyPressed(Key)`로 방송(소비자는 참조 없이 구독). 누른 순간만 방송하고 자동 반복은 훅이 거른다. `WH_KEYBOARD_LL` 등록 + 메인 스레드에서 게임 창이 앞에 없을 때만 통과(판정은 `GameForeground`). 키 매핑은 `Win32KeyMap`에 위임. *OutFocus 전용* 추상화 — 포커스 무관 통합 소스는 `GlobalKeyInput`. 사용 조건: 실행 중에 컴포넌트나 그 GameObject를 껐다 켜지 않는다 — 끌 때 훅 종료 대기가 시간을 넘기면 옛 훅이 남을 수 있고, 그 뒤 다시 켜면 옛 훅의 칸이 덮인다.
- `OutFocusLowLevelHook.cs` — 위아래 두 OutFocus 훅의 공통 부모. 훅 등록·해제, 훅 스레드, 주기적으로 다시 걸기를 맡고, 게임 창이 앞에 없을 때만 보고한다(이유는 [platform.md](../../../../.claude/rules/unity/platform.md)).
- `OutFocusMouseHook.cs` — OutFocus 마우스 버튼 down 3종(left/right/middle)을 **static 이벤트** `ButtonPressed(MouseButton)`로 방송. `WH_MOUSE_LL` 등록 + 같은 포커스 판정. 이동·휠·up·xbutton은 다루지 않는다. 사용 조건: 실행 중에 컴포넌트나 그 GameObject를 껐다 켜지 않는다 — 끌 때 훅 종료 대기가 시간을 넘기면 옛 훅이 남을 수 있고, 그 뒤 다시 켜면 옛 훅의 칸이 덮인다.
- `UserInputClock.cs` — 포커스 무관하게 마지막 버튼 입력(키·마우스) 시각만 드는 static 클래스. `SecondsSinceLastInput` 하나를 내준다. 캐릭터 수면의 무입력 판정은 이것을 쓴다. `GlobalKeyInput`과 달리 어떤 키인지는 알리지 않는다. 관리자 모드로 거르지 않는다.
- `Win32KeyMap.cs` — Win32 가상 키코드 → `UnityEngine.InputSystem.Key` 매핑. 순수 로직(`UnityEngine` 의존 없음 → EditMode 테스트 가능). LL 훅 경로에서 vkCode를 `Key`로 바꿀 때 쓴다.
- `InputSystem_Actions.inputactions` — Unity New Input System 액션 매핑 에셋. 입력 처리 코드와 함께 두기 위해 `Assets/` 루트에서 이쪽으로 이동.

## 작성 컨벤션

- **Editor 보호.** Win32 호출은 Editor에서 절대 실행되지 않게 막는다. Editor에서 실행하면 Unity Editor 자체의 창/입력이 망가진다. 막는 두 방식과 어느 쪽을 쓸지는 [.claude/rules/unity/platform.md](../../../../.claude/rules/unity/platform.md)의 "Editor 보호"가 정본이다.
- **델리게이트 GC 방지.** OS에 넘긴 콜백 델리게이트는 하나마다 칸 하나에 붙잡아 두고, OS가 더는 부를 수 없을 때까지 그 칸을 덮어쓰지 않는다. static/인스턴스 선택과 이유는 [.claude/rules/unity/platform.md](../../../../.claude/rules/unity/platform.md)의 "델리게이트 GC 방지"가 정본이다.
- **콜백 스레드 주의.** WndProc / LL 훅 콜백은 메시지 펌프 스레드에서 호출될 수 있다. `UnityEngine` API 직접 호출 금지 — `ConcurrentQueue`로 enqueue → 메인 스레드 `Update`에서 dequeue.
- **창 동작 정지는 소유자별로 걸고 푼다.** `WindowManager`의 클릭 통과 정지와 가장자리 리사이즈 정지는 `Acquire…Suspend(owner)` / `Release…Suspend(owner)`로 쓴다. owner는 보통 호출하는 컴포넌트 자신(`this`)이다. 여러 곳(뷰포트 편집, 장식 배치, 구름 드래그 등)이 동시에 걸 수 있어서, 한쪽이 풀어도 다른 쪽이 건 정지는 유지되고 모든 소유자가 풀어야 재개된다. 개수 카운터가 아니라 소유자 집합인 이유는 같은 owner의 중복 걸기·중복 풀기를 한 번으로 쳐서 짝이 어긋나도 영구히 꼬이지 않게 하기 위해서다. 정지를 건 컴포넌트는 `OnDisable`에서도 반드시 자기 것을 푼다 — 클릭 통과 정지가 남으면 창이 바탕화면의 모든 클릭을 흡수하고, 사용자에게는 복구 수단이 없다. 리사이즈 쪽 집합은 메인 스레드에서만 고치고, WndProc은 "비었는가"를 미러한 volatile bool만 읽는다.
- **순수 로직은 `UnityEngine` 의존 없이.** `HitTestCalculator`처럼 좌표 계산만 하는 헬퍼는 `using UnityEngine`을 빼서 EditMode 테스트가 가능하게.
- **Namespace 미사용.** 팀 컨벤션에 따라 글로벌 namespace 유지.
