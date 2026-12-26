using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

/// <summary>
/// OutFocus(게임 창이 포커스를 잃은 상태) 전용 저수준 OS 훅의 공통 배관.
/// <c>WH_KEYBOARD_LL</c> / <c>WH_MOUSE_LL</c> 훅을 전용 스레드에서 설치하고 OS 메시지 루프를 유지하며,
/// 콜백이 큐에 적재한 입력을 메인 스레드 <see cref="Update"/>에서 게임 창이 앞에 없을 때만
/// 보고한다(<see cref="IsOutOfFocus"/>).
///
/// 키/마우스 두 훅의 차이는 (1) 설치할 훅 ID (2) 콜백 필터링 (3) dequeue 시 타입 캐스팅뿐이라,
/// 그 3가지만 추상 멤버(<see cref="HookId"/> / <see cref="OnHookMessage"/> / <see cref="OnDequeued"/>)로
/// 노출하고 나머지(전용 스레드·메시지 루프·생명주기·GC 보관·종료)는 여기서 처리한다.
///
/// LL 훅은 *훅을 설치한 스레드*에서 콜백이 디스패치되므로, 메인(프레임) 스레드에 설치하면 매 입력이
/// 프레임 루프를 기다려 시스템 전역 입력이 끊긴다. 그래서 훅을 전용 스레드에서 설치하고 그 스레드가
/// OS 메시지 루프를 유지한다 — 콜백이 프레임과 무관하게 즉시 처리됨.
///
/// 콜백이 제때 답하지 못하면 Windows가 알리지 않고 훅을 떼어 버린다. 그래서 같은 스레드가 <see cref="RehookIntervalMs"/>마다
/// 훅을 다시 건다.
///
/// 싱글톤 <c>Instance</c>·공개 이벤트는 타입별로 달라서 각 서브클래스가 보유한다.
/// </summary>
public abstract class OutFocusLowLevelHook : MonoBehaviour
{
    const uint WM_QUIT = 0x0012;
    const uint WM_TIMER = 0x0113;

    // 훅을 다시 거는 간격. 훅이 떨어지면 길어야 이만큼 입력을 놓친다.
    // 훅이 살아 있는지 묻는 API가 없어서 확인하지 않고 늘 다시 건다. 떼고 거는 두 번의 호출뿐이라 비용은 거의 없다.
    const uint RehookIntervalMs = 10_000;

    delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int x,
            y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr GetModuleHandle(string lpModuleName);

    // 전용 스레드의 메시지 루프 + 종료 신호용.
    [DllImport("user32.dll")]
    static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    static extern UIntPtr SetTimer(IntPtr hWnd, UIntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool KillTimer(IntPtr hWnd, UIntPtr uIDEvent);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentProcessId();

    // OS에 함수 포인터로 넘기는 콜백 — GC 수거를 막으려면 보관해야 한다.
    // *인스턴스* 필드인 이유: 이 베이스를 키/마우스 두 서브클래스가 상속하므로 static이면 두 서브클래스가
    // 같은 저장소를 공유해 한쪽이 다른 쪽 델리게이트를 덮어쓴다(덮인 델리게이트는 GC → 콜백 시 액세스 위반).
    // 인스턴스 필드는 씬당 1개인 싱글톤 컴포넌트가 살아있는 한 루팅되어 GC되지 않는다.
    LowLevelHookProc _proc;
    IntPtr _hookId = IntPtr.Zero;

    // 콜백은 전용 스레드, dequeue는 메인 스레드 Update — 둘을 가르는 큐. 값의 의미는 OnDequeued가 해석.
    readonly ConcurrentQueue<int> _queue = new ConcurrentQueue<int>();

#if !UNITY_EDITOR
    // 훅을 설치·구동하는 전용 스레드.
    Thread _hookThread;
    uint _hookThreadId;
#endif

    /// <summary>설치할 LL 훅 ID (<c>WH_KEYBOARD_LL</c> / <c>WH_MOUSE_LL</c>).</summary>
    protected abstract int HookId { get; }

    /// <summary>전용 스레드에서 호출됨 — UnityEngine API 호출 금지. 필요한 메시지만 골라 <see cref="Enqueue"/>.</summary>
    protected abstract void OnHookMessage(IntPtr wParam, IntPtr lParam);

    /// <summary>메인 스레드 Update에서 OutFocus일 때만 호출 — 큐에서 꺼낸 코드를 캐스팅해 이벤트로 보고.</summary>
    protected abstract void OnDequeued(int code);

    /// <summary>콜백(전용 스레드)에서 입력 코드를 큐에 적재. 메인 스레드 Update가 <see cref="OnDequeued"/>로 소비.</summary>
    protected void Enqueue(int code) => _queue.Enqueue(code);

    protected virtual void OnEnable()
    {
#if !UNITY_EDITOR
        _proc = HookCallback; // GC 방지 보관
        _hookThread = new Thread(HookThreadMain) { IsBackground = true, Name = GetType().Name };
        _hookThread.Start();
#endif
    }

    protected virtual void OnDisable() => StopHookThread();

    protected virtual void OnDestroy() => StopHookThread();

    void OnApplicationQuit() => StopHookThread();

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    void Update()
    {
        if (_queue.IsEmpty)
            return;

        // OutFocus일 때만 보고 — 큐는 InFocus여도 비워준다(누적 방지).
        bool outOfFocus = IsOutOfFocus();
        while (_queue.TryDequeue(out int code))
        {
            if (outOfFocus)
                OnDequeued(code);
        }
    }

    // 켜진 뒤 한 번도 앞에 나온 적이 없는 창은 isFocused가 true로 남는다(자동 실행 등).
    // 그래서 true일 때는 실제로 앞에 있는 창이 이 프로세스의 것인지 OS에 한 번 더 묻는다.
    static bool IsOutOfFocus()
    {
        if (!Application.isFocused)
            return true;

#if UNITY_EDITOR
        return false;
#else
        // 앞 창이 바뀌는 순간에는 비어 있을 수 있다. 그때는 isFocused를 따른다.
        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero)
            return false;

        GetWindowThreadProcessId(foreground, out uint processId);
        return processId != GetCurrentProcessId();
#endif
    }

#if !UNITY_EDITOR
    // 전용 스레드 본체: 이 스레드에서 훅을 설치하고 OS 메시지 루프를 유지한다.
    // WM_QUIT를 받으면 GetMessage가 0을 반환해 루프를 빠져나오고 훅을 해제한다.
    void HookThreadMain()
    {
        _hookThreadId = GetCurrentThreadId();

        var module = System.Diagnostics.Process.GetCurrentProcess().MainModule;
        IntPtr moduleHandle = GetModuleHandle(module.ModuleName);
        InstallHook(moduleHandle);

        // 창 없는 타이머 — 만료되면 이 스레드의 메시지 큐에 WM_TIMER가 들어온다.
        UIntPtr rehookTimer = SetTimer(IntPtr.Zero, UIntPtr.Zero, RehookIntervalMs, IntPtr.Zero);

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message == WM_TIMER)
            {
                // 먼저 떼고 건다. 반대로 하면 잠깐 둘 다 걸려 같은 입력을 두 번 셀 수 있다.
                // 떨어져 있던 동안 놓친 keyup은 자식이 스스로 회복하므로 상태를 비우지 않는다(비우면 누르고 있던 키를 한 번 더 센다).
                RemoveHook();
                InstallHook(moduleHandle);
                continue;
            }

            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        KillTimer(IntPtr.Zero, rehookTimer);
        RemoveHook();
    }

    // 실패하면 _hookId가 비고, 다음 간격에 다시 시도한다.
    void InstallHook(IntPtr moduleHandle) => _hookId = SetWindowsHookEx(HookId, _proc, moduleHandle, 0);

    void RemoveHook()
    {
        if (_hookId == IntPtr.Zero)
            return;

        // Windows가 이미 떼어 냈으면 실패를 돌려주지만, 떼려던 것이니 결과를 보지 않는다.
        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
    }
#endif

    void StopHookThread()
    {
#if !UNITY_EDITOR
        if (_hookThread != null && _hookThread.IsAlive)
        {
            // 전용 스레드의 GetMessage 루프를 깨워 종료시킨다.
            PostThreadMessage(_hookThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _hookThread.Join(1000); // 타임아웃 — WM_QUIT 누락 시 데드락 방지(IsBackground라 프로세스 종료 시 자동 회수)
        }
        _hookThread = null;
#endif
    }

    // 전용 스레드에서 호출됨 — UnityEngine API 호출 금지. nCode 가드만 공통 처리하고 필터는 OnHookMessage에 위임.
    IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
            OnHookMessage(wParam, lParam);
        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }
}
