using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 데스크톱 펫 윈도우의 OS-레벨 설정을 한 곳에서 관리.
///
/// 인스펙터 토글:
///   - alwaysOnTop
///   - hoverAwareClickThrough  (콜라이더·UGUI 위가 아니면 뒤의 창으로 클릭 통과)
///   - borderless              (테두리 + 타이틀바 제거)
///   - maximizeToWorkArea      (taskbar 위 작업영역 가득 채우기)
///   - resizable               (네 변·네 모서리 드래그로 크기 조절 + 상단 중앙 캡션 드래그로 창 이동.
///                              maximizeToWorkArea=true면 무시)
///
/// 고정 기능 (항상 ON):
///   - DWM 투명 배경 (WS_EX_LAYERED + DwmExtendFrameIntoClientArea)
///     ※ Unity 카메라 clear color가 검정(0,0,0)이어야 작동.
///   - 창 모양에서 왼쪽 위 1픽셀 빼기 (뒤의 브라우저가 "가려졌다"고 보고 영상을 멈추지 않게)
///   - PC 종료·로그오프 신호 받기 (WndProc → <see cref="SessionEnding"/>)
///
/// 토글 변경은 부팅 시 1회만 반영 (런타임 변경 미지원).
/// 예외 — 런타임 영역 API: ApplyRegion / TryGetWorkAreaRect / AcquireClickThroughSuspend 등,
/// 그리고 SetTopmost(유저 설정 "항상 위"를 게임 쪽 적용자가 건다. 인스펙터 alwaysOnTop은 그 전까지의 기본값).
///
/// **창 배치의 주인은 정책 레이어(ViewportScreenSettings)다.** 이 클래스는 시키는 대로 놓기만 한다.
/// 창은 작업 영역에 고정이고 평상시 크기가 바뀌지 않으며, 사용자가 설정의 "화면 다시 맞추기"를 누를 때만
/// 다시 잡는다. 근거는 Docs/Development/WindowViewportUIArchitecture.md.
///
/// 빌드 전용 — Editor에서는 모든 Win32 호출 스킵 (Editor 창 보호).
/// </summary>
[DisallowMultipleComponent]
public class WindowManager : MonoBehaviour
{
    // ===== 인스펙터 =====
    [Header("Toggles")]
    [SerializeField, Tooltip("부팅 시의 Topmost. 유저 설정이 있는 씬에서는 적용자가 곧바로 SetTopmost로 덮는다.")]
    private bool _alwaysOnTop = true;

    [SerializeField]
    private bool _hoverAwareClickThrough = true;

    [SerializeField]
    private bool _borderless = true;

    [
        SerializeField,
        Tooltip(
            "부팅 시 1회 작업 영역을 채운다. 창 배치의 주인은 정책 레이어"
                + "(ViewportScreenSettings)이므로, 그것이 있는 씬에서는 반드시 꺼둔다 — 켜면 두 주인이 창을 놓고 다툰다. "
                + "ViewportScreenSettings가 없는 씬 전용."
        )
    ]
    private bool _maximizeToWorkArea = false;

    [
        SerializeField,
        Tooltip(
            "OS 가장자리 리사이즈·상단 캡션 이동을 켠다. 창이 정적인 현행 모델에서는 "
                + "쓰지 않는다(꺼둘 것) — 켜면 사용자가 창을 끌어 작업 영역과 어긋나게 만들 수 있다. "
                + "꺼도 WndProc 서브클래싱은 설치된다(Windows 종료 신호를 받으려고). 창 크기·이동 처리만 빠진다."
        )
    ]
    private bool _resizable = true;

    [Header("Resize (when resizable)")]
    [SerializeField]
    private Vector2Int _minSize = new Vector2Int(200, 200);

    [SerializeField]
    private Vector2Int _maxSize = new Vector2Int(1920, 1080);

    [SerializeField]
    private int _edgeThicknessPx = 6;

    [SerializeField]
    private int _cornerSizePx = 12;

    [SerializeField, Tooltip("상단 중앙 이동 핸들 두께(px). 0이면 이동 핸들 없음.")]
    private int _captionHeightPx = 28;

    [SerializeField, Tooltip("상단 중앙 이동 핸들 폭(px). 0 이하면 상단 전체 폭.")]
    private int _captionWidthPx = 220;

    [Header("Click-Through (when hoverAwareClickThrough)")]
    [Tooltip("폴링에 사용할 카메라. 비워두면 Camera.main을 lazy하게 사용.")]
    [SerializeField]
    private Camera _pollingCamera;

    // ===== 핫존 수치 공개 (시각 안내용) =====
    // 안내 UI(WindowMoveResizeGuide)가 같은 값을 따로 들고 있으면 한쪽만 바뀔 때
    // "보이는 곳 ≠ 잡히는 곳"이 되므로, 핫존의 주인이 값을 읽기 전용으로 노출한다.

    /// <summary>가장자리 리사이즈 핫존 두께(px).</summary>
    public int EdgeThicknessPx => _edgeThicknessPx;

    /// <summary>상단 중앙 이동 핸들 두께(px). 0이면 이동 핸들 없음.</summary>
    public int CaptionHeightPx => _captionHeightPx;

    /// <summary>상단 중앙 이동 핸들 폭(px). 0 이하면 상단 전체 폭.</summary>
    public int CaptionWidthPx => _captionWidthPx;

    /// <summary>
    /// Windows가 종료·로그오프로 이 프로그램을 곧 끝낸다. 이때는 OnApplicationQuit이 불리지 않아(2026-12-23 빌드에서 확인)
    /// 미뤄 둔 저장이 있는 쪽이 여기서 바로 써야 한다. 메인 스레드에서 울리고, 구독자가 돌아온 뒤 프로세스가 언제든 끝날 수 있으므로
    /// 다음 프레임이나 백그라운드로 미루지 않는다. Editor에서는 울리지 않는다.
    /// </summary>
    public static event Action SessionEnding;

    /// <summary>사용자가 창을 직접 옮기거나 크기를 바꿀 수 있는가 = WndProc이 창 크기·이동을 처리하는가.
    /// 창이 정적인 현행 모델에서는 false다. 안내 UI는 이 값이 false면 그리지 않아야 한다 —
    /// 없는 조작을 있는 것처럼 그리면 "보이는 곳 = 잡히는 곳" 원칙이 깨진다.
    /// Editor에서는 Win32를 건드리지 않으므로 항상 false.</summary>
    public bool IsWindowUserResizable => _wndProcInstalled && _sResizable;

    // ===== Win32 상수 =====
    const int GWL_STYLE = -16;
    const int GWL_EXSTYLE = -20;
    const int GWLP_WNDPROC = -4;

    const long WS_CAPTION = 0x00C00000L;
    const long WS_THICKFRAME = 0x00040000L;
    const long WS_MINIMIZEBOX = 0x00020000L;
    const long WS_MAXIMIZEBOX = 0x00010000L;
    const long WS_SYSMENU = 0x00080000L;

    const uint WS_EX_LAYERED = 0x00080000;
    const uint WS_EX_TRANSPARENT = 0x00000020;

    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOZORDER = 0x0004;
    const uint SWP_NOACTIVATE = 0x0010;
    const uint SWP_SHOWWINDOW = 0x0040;
    const uint SWP_FRAMECHANGED = 0x0020;

    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    static readonly IntPtr HWND_TOP = IntPtr.Zero;

    const uint MONITOR_DEFAULT_TO_NEAREST = 2;

    const uint WM_NCHITTEST = 0x0084;
    const uint WM_GETMINMAXINFO = 0x0024;
    const uint WM_EXITSIZEMOVE = 0x0232;
    const uint WM_ENDSESSION = 0x0016;

    const int RGN_DIFF = 4;

    // 창 모양으로 쓸 네모의 한 변. 창보다 늘 커야 한다. 이보다 큰 창은 넘친 부분이 잘린다.
    const int WindowShapeExtentPx = 20000;

    // ===== Win32 구조체 =====
    [StructLayout(LayoutKind.Sequential)]
    struct MARGINS
    {
        public int cxLeftWidth,
            cxRightWidth,
            cyTopHeight,
            cyBottomHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int x,
            y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left,
            Top,
            Right,
            Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    // ===== P/Invoke =====
    [DllImport("user32.dll")]
    static extern uint GetWindowLong(IntPtr hwnd, int nIndex);

    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr hwnd, int nIndex, uint dwNewLong);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr hwndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    // 창 프로시저를 다루는 두 함수는 Unicode판이어야 한다. ANSI판으로 바꿔 끼우면 창이 ANSI 창이 되어 한글 등 글자 메시지가 깨진다.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    [DllImport("user32.dll")]
    static extern int SetWindowRgn(IntPtr hwnd, IntPtr hRgn, bool bRedraw);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    static extern int CombineRgn(IntPtr hrgnDst, IntPtr hrgnSrc1, IntPtr hrgnSrc2, int iMode);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr hObject);

    // ===== WndProc 서브클래싱용 static 상태 =====
    // OS에 함수 포인터로 넘기는 델리게이트와 그 콜백이 접근하는 데이터는 static이어야 한다.
    // 인스턴스 필드만 두면 GC가 델리게이트를 수거한 뒤 OS가 호출할 때 액세스 위반.
    delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    static WndProcDelegate _newProcDelegate;
    static IntPtr _originalProc = IntPtr.Zero;
    static IntPtr _hwndStatic = IntPtr.Zero;

    // 메시지 펌프 스레드의 WndProc에서 참조하는 인스펙터 값들의 미러 (단일 인스턴스 가정)
    static int _sEdge,
        _sCorner,
        _sCaptionH,
        _sCaptionW;
    static int _sMinW,
        _sMinH,
        _sMaxW,
        _sMaxH;
    static bool _sAlwaysOnTopForExitSizeMove;
    static bool _sResizable; // 꺼져 있으면 WndProc은 창 크기·이동 메시지를 건드리지 않는다
    static volatile bool _sResizeSuspended; // _resizeSuspendOwners가 비어 있지 않은가의 미러 — 메인 스레드만 쓴다

    // ===== 런타임 상태 =====
    IntPtr _hwnd = IntPtr.Zero;
    bool _wndProcInstalled = false;
    bool _isClickThroughOn = false; // Win32의 WS_EX_TRANSPARENT 비트와 동기화된 캐시
    Camera _camera;

    // 정지를 건 소유자들. 하나라도 남아 있으면 정지 상태다 — 한 소유자가 풀어도 다른 소유자의 정지는 유지된다.
    // 개수 카운터가 아니라 집합인 이유: 같은 소유자의 중복 걸기·중복 풀기를 한 번으로 쳐야
    // 짝이 안 맞는 해제 한 번에 정지가 영구히 어긋나지 않는다.
    readonly HashSet<object> _clickThroughSuspendOwners = new HashSet<object>();
    readonly HashSet<object> _resizeSuspendOwners = new HashSet<object>();

    void Awake()
    {
        if (!TryAcquireHwnd())
            return;

        ApplyWindowLook();
        if (Screen.fullScreenMode != FullScreenMode.Windowed)
            StartCoroutine(ReturnToWindowed());

        // Maximize는 윈도우가 실제로 표시된 뒤 적용해야 안정적이라 코루틴으로 지연.
        // (즉시 호출하면 위치/크기가 잡히지 않는 경우가 있다.)
        if (_maximizeToWorkArea)
            StartCoroutine(ApplyMaximizeAfterReady());

        _sResizable = _resizable && !_maximizeToWorkArea;
        _sAlwaysOnTopForExitSizeMove = _alwaysOnTop;
        InstallWndProc();
    }

    /// <summary>
    /// Editor 보호의 유일한 컴파일 분기. HWND는 빌드에서만 잡고, Editor에서는 늘 false다.
    /// 나머지 Win32 경로는 전부 `_hwnd == IntPtr.Zero`면 멈추므로 따로 #if를 두지 않는다.
    /// 그래서 인스펙터 토글을 읽는 판단 코드는 Editor에서도 컴파일되어(실행은 안 됨) 빌드와 같은 코드가 검사된다.
    /// </summary>
    bool TryAcquireHwnd()
    {
#if UNITY_EDITOR
        return false;
#else
        _hwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        _hwndStatic = _hwnd;

        if (_hwnd == IntPtr.Zero)
        {
            Debug.LogError("[WindowManager] HWND 획득 실패 — 윈도우 설정 스킵");
            return false;
        }
        return true;
#endif
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    void Update()
    {
        if (!_hoverAwareClickThrough || _clickThroughSuspendOwners.Count > 0 || _hwnd == IntPtr.Zero)
            return;

        // Camera.main이 씬 로드 직후엔 null일 수 있어 lazy로 가져옴.
        if (_camera == null)
        {
            _camera = _pollingCamera != null ? _pollingCamera : Camera.main;
            if (_camera == null)
                return;
        }

        PollClickThrough();
    }

    void OnDestroy() => UninstallWndProc();

    void OnApplicationQuit() => UninstallWndProc();

    void ApplyWindowLook()
    {
        if (_borderless)
            ApplyBorderless();

        // DWM 투명 배경 (고정 ON). Borderless 다음, AOT 이전에 적용.
        ApplyTransparentBackground();
        CutCornerPixel();

        if (_alwaysOnTop)
            ApplyAlwaysOnTop();
    }

    /// <summary>
    /// 전체 화면으로 켜졌으면 창 모드로 되돌린다. Unity는 전체 화면 여부를 PC에 저장해 두고 다음 실행에 다시 쓴다.
    /// 예전 버전에서 Alt+Enter로 전체 화면이 된 PC는 단축키를 막은 지금 스스로 돌아올 길이 없다.
    ///
    /// 전환할 때 Unity가 창 스타일을 새로 쓰므로, 끝난 뒤 창 모습을 다시 건다.
    /// 정책 레이어의 첫 배치(ViewportScreenSettings.Start)보다 먼저 끝나야 창이 작업 영역에 놓인다.
    /// </summary>
    IEnumerator ReturnToWindowed()
    {
        Screen.fullScreenMode = FullScreenMode.Windowed;
        yield return null;
        while (Screen.fullScreenMode != FullScreenMode.Windowed)
            yield return null;
        yield return null;

        ApplyWindowLook();
        // Unity가 클릭 통과 비트를 지웠을 수 있어 캐시를 실제 값에 맞춘다.
        _isClickThroughOn = (GetWindowLong(_hwnd, GWL_EXSTYLE) & WS_EX_TRANSPARENT) != 0;
    }

    // ===== Borderless =====
    void ApplyBorderless()
    {
        // 마스크 방식: 기존 스타일 비트를 보존하면서 캡션/리사이즈 보더/시스템 메뉴만 제거.
        // (GWL_STYLE을 통째 덮어쓰는 옛 방식은 Unity가 켜둔 비트까지 날려서 위험.)
        long current = (long)GetWindowLong(_hwnd, GWL_STYLE);
        long newStyle = current & ~WS_CAPTION & ~WS_THICKFRAME & ~WS_MINIMIZEBOX & ~WS_MAXIMIZEBOX & ~WS_SYSMENU;
        SetWindowLong(_hwnd, GWL_STYLE, (uint)newStyle);

        SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
    }

    // ===== DWM 투명 배경 =====
    void ApplyTransparentBackground()
    {
        // WS_EX_LAYERED는 Win8+ DWM에서 DwmExtendFrame과 양립 가능하며,
        // hoverAwareClickThrough(WS_EX_TRANSPARENT 토글)의 전제이기도 하다.
        uint exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED);

        // 모든 변을 -1로 두면 클라이언트 전체에 DWM 프레임이 확장되어
        // 백버퍼의 알파 < 1 픽셀이 데스크톱과 합성된다.
        MARGINS m = new MARGINS
        {
            cxLeftWidth = -1,
            cxRightWidth = -1,
            cyTopHeight = -1,
            cyBottomHeight = -1,
        };
        DwmExtendFrameIntoClientArea(_hwnd, ref m);
    }

    // ===== 창 모양 =====
    /// <summary>
    /// 창 모양(그려지고 클릭되는 범위)에서 왼쪽 위 1픽셀을 뺀다. ApplyRegion이 정하는 창의 위치·크기와는 다르다.
    ///
    /// 크롬 계열 브라우저는 네모난 큰 창이 앞에 있으면 투명해도 자기가 다 가려졌다고 보고 영상을 멈춘다.
    /// 모양이 네모가 아니면 가리는 창으로 치지 않는다. 한 행을 통째로 빼면 다시 네모가 되어 소용없다.
    ///
    /// 모양의 좌표는 창의 왼쪽 위가 기준이라, 창을 옮기거나 크기를 바꿔도 다시 걸 필요가 없다.
    /// </summary>
    void CutCornerPixel()
    {
        IntPtr shape = CreateRectRgn(0, 0, WindowShapeExtentPx, WindowShapeExtentPx);
        IntPtr corner = CreateRectRgn(0, 0, 1, 1);
        CombineRgn(shape, shape, corner, RGN_DIFF);
        DeleteObject(corner);

        // 성공하면 Windows가 shape를 소유하므로 지우지 않는다.
        if (SetWindowRgn(_hwnd, shape, true) == 0)
            DeleteObject(shape);
    }

    // ===== Always On Top =====
    void ApplyAlwaysOnTop()
    {
        SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
    }

    /// <summary>창을 다른 창들 위에 고정할지 바꾼다. 유저 설정 "항상 위"의 입구.
    /// 창을 활성화하지 않는다(SWP_NOACTIVATE) — 설정을 바꾸는 순간 포커스를 빼앗지 않게.
    /// HWND는 Awake에서 잡히므로 그 전이나 Editor에서는 값만 기억한다.</summary>
    public void SetTopmost(bool topmost)
    {
        _alwaysOnTop = topmost;
        _sAlwaysOnTopForExitSizeMove = topmost;
        if (_hwnd == IntPtr.Zero)
            return;
        SetWindowPos(
            _hwnd,
            topmost ? HWND_TOPMOST : HWND_NOTOPMOST,
            0,
            0,
            0,
            0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE
        );
    }

    // ===== Maximize To Work Area =====
    IEnumerator ApplyMaximizeAfterReady()
    {
        for (int i = 0; i < 10; i++)
            yield return null;
        ApplyMaximizeToWorkArea();
    }

    void ApplyMaximizeToWorkArea()
    {
        IntPtr monitor = MonitorFromWindow(_hwnd, MONITOR_DEFAULT_TO_NEAREST);
        MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
        if (!GetMonitorInfo(monitor, ref mi))
            return;

        int x = mi.rcWork.Left;
        int y = mi.rcWork.Top;
        int w = mi.rcWork.Right - mi.rcWork.Left;
        int h = mi.rcWork.Bottom - mi.rcWork.Top;

        SetWindowPos(_hwnd, HWND_TOP, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    // ===== 런타임 영역 API (뷰포트 정책용) =====
    // _hwnd는 빌드에서만 획득되므로(TryAcquireHwnd) Editor에서는 전부 자연 no-op — 별도 #if 불필요.

    /// <summary>창을 지정 스크린 좌표 rect로 배치. 평시 "창 = 뷰포트" 적용 경로.</summary>
    public void ApplyRegion(int x, int y, int width, int height)
    {
        if (_hwnd == IntPtr.Zero)
            return;
        SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>
    /// 창을 현재 모니터 전체(rcMonitor)로 확장.
    ///
    /// ⚠️ **deprecated — 호출자가 없다.** 창이 작업 영역에 고정된 뒤로 "모니터 전체로 확장"이 필요한
    /// 경로가 사라졌다(편집 모드도 이미 작업 영역 전체를 쓴다). 게다가 이 함수는 rcMonitor를 쓰므로
    /// **작업표시줄을 덮는다** — 클릭 통과가 고장 났을 때의 마지막 탈출구를 없애는 셈이라 새 코드에서
    /// 쓰면 안 된다. 작업 영역이 필요하면 TryGetWorkAreaRect + ApplyRegion을 쓴다.
    /// 남겨둔 이유는 되돌릴 여지 하나뿐이다.
    /// </summary>
    public void ApplyMonitorFullscreen()
    {
        if (_hwnd == IntPtr.Zero)
            return;
        if (!TryGetMonitorInfo(out MONITORINFO mi))
            return;
        SetWindowPos(
            _hwnd,
            IntPtr.Zero,
            mi.rcMonitor.Left,
            mi.rcMonitor.Top,
            mi.rcMonitor.Right - mi.rcMonitor.Left,
            mi.rcMonitor.Bottom - mi.rcMonitor.Top,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED
        );
    }

    /// <summary>
    /// 현재 창이 있는 모니터의 **작업 영역** rect(작업표시줄을 뺀 영역, 스크린 좌표, 픽셀).
    /// 베이스 공간 크기의 원천이자 창을 놓을 자리. Editor/획득 실패 시 false.
    ///
    /// 작업표시줄을 비워두는 것은 안전장치다 — 클릭 통과가 고장 나 창이 모든 클릭을 흡수해도
    /// 사용자가 작업표시줄로 앱을 닫을 수 있다. (작업표시줄 자동 숨김이 켜져 있으면 rcWork가
    /// 모니터 전체가 되어 이 방어가 사라지므로, 기하학만으로 안전을 보장하지는 않는다.)
    /// </summary>
    public bool TryGetWorkAreaRect(out RectInt workAreaRect)
    {
        workAreaRect = default;
        if (_hwnd == IntPtr.Zero)
            return false;
        if (!TryGetMonitorInfo(out MONITORINFO mi))
            return false;
        workAreaRect = new RectInt(
            mi.rcWork.Left,
            mi.rcWork.Top,
            mi.rcWork.Right - mi.rcWork.Left,
            mi.rcWork.Bottom - mi.rcWork.Top
        );
        return true;
    }

    /// <summary>현재 창이 있는 모니터의 전체 rect(작업표시줄 포함, 스크린 좌표, 픽셀).
    /// Editor/획득 실패 시 false.
    ///
    /// ⚠️ **호출자가 없다.** 베이스 공간의 원천이 작업 영역으로 바뀌면서 쓰이지 않게 됐다.
    /// 지우지 않은 것은 "모니터 전체"가 필요한 경로(다중 모니터 선택 등)가 나중에 생길 수 있어서다.
    /// 베이스 공간·창 배치에는 TryGetWorkAreaRect를 쓴다.</summary>
    public bool TryGetMonitorRect(out RectInt monitorRect)
    {
        monitorRect = default;
        if (_hwnd == IntPtr.Zero)
            return false;
        if (!TryGetMonitorInfo(out MONITORINFO mi))
            return false;
        monitorRect = new RectInt(
            mi.rcMonitor.Left,
            mi.rcMonitor.Top,
            mi.rcMonitor.Right - mi.rcMonitor.Left,
            mi.rcMonitor.Bottom - mi.rcMonitor.Top
        );
        return true;
    }

    // 정지 API는 소유자별로 걸고 푼다. 소유자는 보통 호출하는 컴포넌트 자신(this)이다.
    // 같은 소유자가 두 번 걸거나 두 번 풀어도 한 번으로 치고, 모든 소유자가 풀었을 때만 재개한다.
    // 건 쪽은 파괴될 때(OnDisable)도 반드시 자기 것을 풀어야 한다 — 남으면 창이 모든 클릭을 흡수한다.

    /// <summary>가장자리 리사이즈(WndProc NCHITTEST)를 정지한다. 뷰포트 편집 중에는
    /// 뷰포트 조정을 핸들 UI가 맡아 OS 리사이즈가 무의미하고,
    /// 가장자리 클릭이 리사이즈로 오인되면 편집 핸들 조작과 충돌한다.</summary>
    public void AcquireResizeSuspend(object owner)
    {
        _resizeSuspendOwners.Add(owner);
        _sResizeSuspended = true;
    }

    /// <summary>owner가 건 리사이즈 정지를 푼다. 다른 소유자가 남아 있으면 정지는 유지된다.
    /// 걸지 않은 owner로 불러도 안전하다.</summary>
    public void ReleaseResizeSuspend(object owner)
    {
        _resizeSuspendOwners.Remove(owner);
        _sResizeSuspended = _resizeSuspendOwners.Count > 0;
    }

    /// <summary>hover 클릭 통과 폴링을 정지한다. 뷰포트 편집 중에는 빈 공간에서도
    /// 핸들 드래그가 잡혀야 하므로 정지하고, 통과 상태면 즉시 해제한다.</summary>
    public void AcquireClickThroughSuspend(object owner)
    {
        _clickThroughSuspendOwners.Add(owner);
        if (_isClickThroughOn && _hwnd != IntPtr.Zero)
        {
            ApplyClickThrough(false);
            _isClickThroughOn = false;
        }
    }

    /// <summary>owner가 건 클릭 통과 정지를 푼다. 모든 소유자가 풀면 다음 Update부터 폴링이 재개된다.
    /// 걸지 않은 owner로 불러도 안전하다.</summary>
    public void ReleaseClickThroughSuspend(object owner) => _clickThroughSuspendOwners.Remove(owner);

    /// <summary>현재 창 rect(스크린 좌표, 픽셀). Editor/획득 실패 시 false.</summary>
    public bool TryGetWindowRect(out RectInt windowRect)
    {
        windowRect = default;
        if (_hwnd == IntPtr.Zero)
            return false;
        if (!GetWindowRect(_hwnd, out RECT r))
            return false;
        windowRect = new RectInt(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        return true;
    }

    /// <summary>
    /// 현재 OS 커서를 Unity 화면 좌표(좌하단 원점)로 변환한다.
    /// 클릭 통과 중 Input System의 포인터 좌표가 멈출 수 있는 소비자용 API.
    /// </summary>
    public bool TryGetUnityScreenCursorPosition(out Vector2 position)
    {
        position = default;
        if (!TryGetCursorContext(out _, out _, out Vector2 cursorPosition))
            return false;
        position = cursorPosition;
        return true;
    }

    bool TryGetMonitorInfo(out MONITORINFO mi)
    {
        mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
        IntPtr monitor = MonitorFromWindow(_hwnd, MONITOR_DEFAULT_TO_NEAREST);
        return GetMonitorInfo(monitor, ref mi);
    }

    // ===== Click-Through 폴링 =====
    void PollClickThrough()
    {
        // (A) 매 프레임 — 가벼운 판단
        if (!TryGetCursorContext(out POINT screenPt, out RECT win, out Vector2 cursorPosition))
            return;

        int unityX = Mathf.RoundToInt(cursorPosition.x);
        int unityY = Mathf.RoundToInt(cursorPosition.y);

        Vector3 worldPt = _camera.ScreenToWorldPoint(new Vector3(unityX, unityY, 0f));
        bool overInteractable = Physics2D.OverlapPoint(new Vector2(worldPt.x, worldPt.y)) != null;

        // UGUI(버튼·패널) 위에서도 클릭이 잡혀야 한다. Input System의 포인터는 클릭 통과 ON일 때
        // 갱신이 멈출 수 있으므로 IsPointerOverGameObject 대신 좌표를 직접 넣어 레이캐스트.
        bool overUI = !overInteractable && IsPointerOverUI(unityX, unityY);

        // Resizable이 같이 켜진 경우, 리사이즈/이동 핫존 위에서는 click-through OFF로 유지
        // (그렇지 않으면 OS가 마우스 메시지를 통과시켜 NCHITTEST가 안 옴 → 리사이즈·이동 불가).
        bool overResizeZone = false;
        if (IsWindowUserResizable && !_sResizeSuspended)
        {
            var zone = HitTestCalculator.Calculate(
                screenPt.x,
                screenPt.y,
                win.Left,
                win.Top,
                win.Right,
                win.Bottom,
                _edgeThicknessPx,
                _cornerSizePx,
                _captionHeightPx,
                _captionWidthPx
            );
            overResizeZone = (zone != ResizeHitZone.None);
        }

        bool shouldBeOn = !overInteractable && !overUI && !overResizeZone;

        // (B) 변할 때만 — Win32 콜
        if (shouldBeOn != _isClickThroughOn)
        {
            ApplyClickThrough(shouldBeOn);
            _isClickThroughOn = shouldBeOn;
        }
    }

    private bool TryGetCursorContext(out POINT screenPoint, out RECT windowRect, out Vector2 unityPosition)
    {
        screenPoint = default;
        windowRect = default;
        unityPosition = default;

        if (_hwnd == IntPtr.Zero || !GetCursorPos(out screenPoint) || !GetWindowRect(_hwnd, out windowRect))
            return false;

        int clientX = screenPoint.x - windowRect.Left;
        int clientYFromTop = screenPoint.y - windowRect.Top;
        int windowHeight = windowRect.Bottom - windowRect.Top;
        unityPosition = new Vector2(clientX, windowHeight - clientYFromTop);
        return true;
    }

    // UI 레이캐스트 재사용 버퍼 — 매 프레임 할당 방지
    static readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>();
    PointerEventData _uiPointerData;

    bool IsPointerOverUI(float screenX, float screenY)
    {
        EventSystem es = EventSystem.current;
        if (es == null)
            return false;

        if (_uiPointerData == null)
            _uiPointerData = new PointerEventData(es);
        _uiPointerData.position = new Vector2(screenX, screenY);

        _uiRaycastResults.Clear();
        es.RaycastAll(_uiPointerData, _uiRaycastResults);
        bool over = _uiRaycastResults.Count > 0;
        _uiRaycastResults.Clear();
        return over;
    }

    void ApplyClickThrough(bool on)
    {
        uint exStyle = GetWindowLong(_hwnd, GWL_EXSTYLE);
        if (on)
            exStyle |= WS_EX_TRANSPARENT;
        else
            exStyle &= ~WS_EX_TRANSPARENT;
        SetWindowLong(_hwnd, GWL_EXSTYLE, exStyle);
    }

    // ===== WndProc 서브클래싱 (종료 신호 + Resizable) =====
    void InstallWndProc()
    {
        _sEdge = _edgeThicknessPx;
        _sCorner = _cornerSizePx;
        _sCaptionH = _captionHeightPx;
        _sCaptionW = _captionWidthPx;
        _sMinW = _minSize.x;
        _sMinH = _minSize.y;
        _sMaxW = _maxSize.x;
        _sMaxH = _maxSize.y;

        _newProcDelegate = SubclassedWndProc;
        IntPtr newProcPtr = Marshal.GetFunctionPointerForDelegate(_newProcDelegate);
        _originalProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, newProcPtr);
        _wndProcInstalled = true;
    }

    void UninstallWndProc()
    {
        if (!_wndProcInstalled || _originalProc == IntPtr.Zero || _hwndStatic == IntPtr.Zero)
            return;

        SetWindowLongPtr(_hwndStatic, GWLP_WNDPROC, _originalProc);
        _wndProcInstalled = false;
        // _originalProc/_newProcDelegate는 의도적으로 유지 — 원복 이후에도 이미 디스패치된
        // 메시지가 우리 프로시저로 들어올 수 있어, Zero화하면 CallWindowProc(Zero)로
        // 종료 시 간헐 액세스 위반이 난다 (리뷰 합의). 프로세스 종료가 정리를 맡는다.
    }

    // ---- 이하 static. 메시지 펌프 스레드에서 호출될 수 있으므로 인스턴스 멤버 접근 금지. ----

    static IntPtr SubclassedWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_ENDSESSION && wParam != IntPtr.Zero)
            RaiseSessionEnding();

        // 창이 정적일 때는 크기·이동 메시지를 원래 프로시저에 그대로 넘긴다.
        // 여기서 처리하면 WM_GETMINMAXINFO가 창을 _maxSize에 가둬 큰 모니터를 다 덮지 못한다.
        if (!_sResizable)
            return CallWindowProc(_originalProc, hwnd, msg, wParam, lParam);

        switch (msg)
        {
            case WM_NCHITTEST:
                if (_sResizeSuspended)
                    break; // 정지 중엔 기본 처리(HTCLIENT)로 — 리사이즈 히트존 무시
                return HandleNCHitTest(lParam);

            case WM_GETMINMAXINFO:
                HandleGetMinMaxInfo(lParam);
                break;

            case WM_EXITSIZEMOVE:
                // 리사이즈 종료 후 드물게 Topmost가 풀리는 케이스 보정.
                // (invariant의 주인이 직접 보정 — 단일 클래스 안이라 책임 누수 아님.)
                if (_sAlwaysOnTopForExitSizeMove)
                {
                    SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                break;
        }

        return CallWindowProc(_originalProc, hwnd, msg, wParam, lParam);
    }

    // WM_ENDSESSION의 wParam이 0이면 종료가 취소된 것이라 부르지 않는다. 앞서 오는 WM_QUERYENDSESSION은 물어보는 단계라 쓰지 않는다.
    // 창을 만든 스레드가 이 메시지를 받고, Unity 창은 메인 스레드가 만든다. 그래서 큐로 넘기지 않고 여기서 바로 울린다 —
    // 이 함수가 끝나면 프로세스가 끝날 수 있어 다음 Update를 기다릴 수 없다.
    static void RaiseSessionEnding()
    {
        try
        {
            SessionEnding?.Invoke();
        }
        catch (Exception e)
        {
            // 예외가 네이티브 호출부로 새어 나가면 프로세스가 비정상 종료된다.
            Debug.LogException(e);
        }
    }

    static IntPtr HandleNCHitTest(IntPtr lParam)
    {
        // lParam 인코딩: 하위 16비트 = X, 상위 16비트 = Y (스크린 좌표).
        // 멀티 모니터에서 음수 좌표 가능 → signed short로 캐스트 필수.
        long lp = lParam.ToInt64();
        int mouseX = (short)(lp & 0xFFFF);
        int mouseY = (short)((lp >> 16) & 0xFFFF);

        if (!GetWindowRect(_hwndStatic, out RECT rect))
            return (IntPtr)ResizeHitZoneExtensions.HTCLIENT;

        var zone = HitTestCalculator.Calculate(
            mouseX,
            mouseY,
            rect.Left,
            rect.Top,
            rect.Right,
            rect.Bottom,
            _sEdge,
            _sCorner,
            _sCaptionH,
            _sCaptionW
        );

        return (IntPtr)zone.ToHitTestCode();
    }

    static void HandleGetMinMaxInfo(IntPtr lParam)
    {
        var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        info.ptMinTrackSize = new POINT { x = _sMinW, y = _sMinH };
        info.ptMaxTrackSize = new POINT { x = _sMaxW, y = _sMaxH };
        Marshal.StructureToPtr(info, lParam, false);
    }
}
