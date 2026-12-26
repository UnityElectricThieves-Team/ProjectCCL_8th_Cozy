---
paths:
  - "Project_Cozy/Assets/Scripts/**/*.cs"
---

# C# / Unity 스크립트 규칙

## 코딩 스타일

- **Namespace 미사용.** 글로벌 namespace를 유지한다. 게임 코드(`Assets/Scripts/`)에만 적용되는 규칙이다 — `Tool/`의 WPF 프로젝트는 `namespace CollectionTool`을 쓴다. 예외: `PerformanceSetting/PerformanceSensitiveAttribute.cs` — 아래 "분석기" 절.
- 클래스명·메서드명은 `PascalCase`, 필드·로컬은 `camelCase`.
- 들여쓰기·중괄호·줄바꿈 같은 코드 모양은 포매터 CSharpier가 정한다. 고친 파일은 `dotnet csharpier format <파일>`로 맞춘다. 사람이 모양을 고르지 않게 해서 diff에 모양 변경이 섞이지 않게 하려는 것이다. 이름 규칙(위 줄)은 포매터가 다루지 않으므로 그대로 지킨다.

## Unity API 사용 시

- **`Update()` 안에서 `GetComponent` / `Find` 계열 호출 금지.** Awake/Start에서 캐시.
- `Instantiate` / `Destroy`는 GC 압박이 크다 — 자주 생성/파괴되는 객체는 풀링 검토.
- 코루틴 사용 시 종료 조건 명시. 무한 코루틴은 컴포넌트 비활성화 시 자동 종료되지 않는 케이스 주의.

## 데스크톱 펫 특성 주의

이 프로젝트는 바탕화면에 항상 떠 있는 게임이다. **리소스 점유율이 곧 사용자 경험**이다.

- 매 프레임 할당이 발생하는 패턴(LINQ 체인, 문자열 연결 등) 피하기.
- 불필요한 `Debug.Log`는 빌드에서 제거하거나 `[Conditional]`로 가드.
- 항상 떠 있어야 하므로 메모리 누수에 특히 주의. 이벤트 구독은 반드시 해제.

## 분석기

Unity 컴파일에 Roslyn 분석기가 걸려 있다. 컴파일은 통과하지만 동작이 틀리거나 느린 코드를 Unity 콘솔과 IDE에서 경고로 잡기 위해서다. 분석기 DLL은 `Assets/Analyzers/`에 있고, asmdef가 없어서 `Scripts/`뿐 아니라 `Editor/` 스크립트와 로컬 패키지(UniTask)에도 걸린다.

- **Microsoft.Unity.Analyzers** — 유니티 전용 함정(`UNT` 경고)을 잡는다. 예를 들어 유니티 오브젝트에 `?.`·`??`를 쓰면 파괴된 오브젝트를 null로 보지 못한다.
- **할당 검사(PerformanceSensitiveAnalyzers)** — `[Roslyn.Utilities.PerformanceSensitive("per-frame")]`를 붙인 메서드 안의 숨은 할당(박싱, 클로저, `params` 배열, 문자열 연결, 참조형 열거자, 메서드 그룹 델리게이트)을 `HAA` 경고로 잡는다. **속성을 붙인 메서드의 본문만 보고, 붙이지 않은 메서드와 그 메서드가 부르는 다른 메서드 안은 보지 않는다.**
  - **매 프레임 도는 메서드(`Update`·`LateUpdate`·`FixedUpdate`)에는 이 속성을 붙인다.** 이 게임은 바탕화면에 늘 떠 있어서 매 프레임 할당이 곧 GC 끊김과 메모리 증가로 이어지는데, 눈으로는 박싱·클로저를 놓치기 쉽다. 예제·시험용 코드(`Examples/` 등)와 쓰지 않는 코드는 빼도 된다.
  - 인자 문자열은 원래 성능 문제를 적은 문서 주소 자리지만 이 프로젝트에는 그런 문서가 없어 `"per-frame"` 하나로 통일한다.
  - 속성 클래스는 패키지가 준 원본을 그대로 옮긴 `PerformanceSetting/PerformanceSensitiveAttribute.cs`다. **분석기가 이 속성을 `Roslyn.Utilities.PerformanceSensitiveAttribute`라는 이름으로 찾기 때문에, 이 파일만 namespace를 쓴다.** namespace를 지우거나 이름을 바꾸면 컴파일은 통과하지만 검사가 오류 없이 꺼진다. 원본의 `[Conditional]` 덕분에 속성은 빌드 결과물에 남지 않는다. 클래스가 `internal`이라 게임 코드(`Assembly-CSharp`)에서만 쓸 수 있다.
- 분석기 DLL을 더 넣거나 바꾸는 일은 [asset-editing.md](asset-editing.md) 등급표의 3등급이다. DLL의 플랫폼 체크를 잘못 두면 게임 빌드에 섞여 들어간다.

## 저장·에셋이 기대는 코드를 바꿀 때

직렬화 필드·저장 형식 필드·enum·UnityEvent가 부르는 메서드·이름 짝·경로 상수의 이름이나 순서를 바꾸거나, MonoBehaviour·ScriptableObject의 클래스·파일 이름을 바꾸거나 옮길 때는 [asset-editing.md](asset-editing.md)의 C# 절을 따른다. 컴파일은 통과하는데 프리팹 값이나 저장값이 조용히 사라지는 변경이라서다.

## 테스트 가능성

- Unity API 의존 없이 풀 수 있는 순수 로직(좌표 계산, 상태 머신 등)은 `UnityEngine` 의존을 빼서 EditMode 테스트가 가능하게.
- 예: `Project_Cozy/Assets/Scripts/Platform/Window/HitTestCalculator.cs`.

## 새 스크립트 추가 시

- 컨트롤러·AI·친밀도 등 게임 로직은 `Project_Cozy/Assets/Scripts/` 아래에.
- OS 의존 코드(Win32 / WinAPI / P/Invoke)는 **반드시** `Project_Cozy/Assets/Scripts/Platform/`에 (자세한 규칙은 platform.md).
- 캐릭터 자산 폴더(`Assets/Art/Characters/`)에 스크립트를 두지 않는다.
