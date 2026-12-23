using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// 이 게임이 한 PC에서 하나만 돌게 한다. 첫 씬을 불러오기 전에 이름 붙은 뮤텍스를 잡고, 이미 다른 실행이 쥐고 있으면
/// 아무것도 불러오지 않고 바로 끝낸다.
///
/// 둘이 동시에 돌면 같은 저장 파일을 번갈아 덮어써서 진행이 사라진다. 자동 실행이 두 경로(시작 프로그램 레지스트리와
/// 작업 스케줄러)로 나뉘어 있어 둘 다 남는 경우가 생길 수 있고, 사용자가 실행 파일을 두 번 누를 수도 있다.
///
/// 관리자 권한으로 다시 실행한 프로세스(<see cref="ProcessElevation.RelaunchArgument"/>가 붙은 것)는 바로 끝내지 않고,
/// 옛 프로세스가 저장을 마치고 끝날 때까지 뮤텍스를 기다린다. 이때 창은 이미 떠 있는데 투명하게 만드는
/// <see cref="WindowManager"/>는 아직 돌지 않아 화면이 하얗게 덮이므로, 기다리는 동안 창을 숨긴다.
///
/// 관리자 권한 프로세스가 만든 뮤텍스는 일반 권한 프로세스가 열지 못한다(접근 거부). 그것도 "이미 돌고 있다"로 본다.
///
/// 빌드 전용 — 에디터에서는 아무것도 하지 않는다.
/// </summary>
public static class SingleInstanceGuard
{
    private const string MutexName = @"Local\ProjectCozy.SingleInstance";
    private const uint WAIT_OBJECT_0 = 0;
    private const uint WAIT_ABANDONED = 0x80;
    private const int ERROR_ALREADY_EXISTS = 183;

    // 다시 실행한 프로세스가 옛 프로세스의 종료(저장 포함)를 기다리는 최대 시간.
    private const uint RelaunchWaitMilliseconds = 15000;

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateMutex(IntPtr attributes, bool initialOwner, string name);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

#if !UNITY_EDITOR
    // 프로세스가 끝날 때까지 쥐고 있다가 OS가 놓게 둔다. 닫지 않는다.
    // 뮤텍스는 잡은 스레드가 주인이다 — 여기서는 메인 스레드라 프로세스가 끝날 때까지 산다.
    private static IntPtr _mutex;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Acquire()
    {
#if !UNITY_EDITOR
        bool relaunched = Array.IndexOf(Environment.GetCommandLineArgs(), ProcessElevation.RelaunchArgument) >= 0;

        _mutex = CreateMutex(IntPtr.Zero, false, MutexName);
        if (_mutex == IntPtr.Zero)
        {
            // 열지 못했다 = 다른 권한의 실행이 만든 뮤텍스가 있다. 그쪽이 관리자 권한이므로 이 실행이 물러난다.
            ExitDuplicate($"다른 실행이 뮤텍스를 쥐고 있음 (오류 {Marshal.GetLastWin32Error()})");
            return;
        }

        bool alreadyExisted = Marshal.GetLastWin32Error() == ERROR_ALREADY_EXISTS;
        uint result = WaitForSingleObject(_mutex, 0);
        if (result != WAIT_OBJECT_0 && result != WAIT_ABANDONED && alreadyExisted && relaunched)
            result = WaitWithWindowHidden();
        // 옛 프로세스가 놓지 않고 끝나면 '버려짐'으로 넘어온다. 그래도 이제 이 실행이 주인이다.
        if (result != WAIT_OBJECT_0 && result != WAIT_ABANDONED)
            ExitDuplicate("이미 실행 중");
#endif
    }

#if !UNITY_EDITOR
    private static uint WaitWithWindowHidden()
    {
        // MainWindowHandle은 보이는 창만 찾는다. 아직 창이 없으면 Zero라 숨길 것도 없다.
        IntPtr hwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        if (hwnd != IntPtr.Zero)
            ShowWindow(hwnd, SW_HIDE);

        uint result = WaitForSingleObject(_mutex, RelaunchWaitMilliseconds);

        // 넘겨받지 못했으면 곧 끝나므로 숨긴 채로 둔다. 넘겨받았으면 WindowManager가 창을 찾을 수 있게 다시 보인다.
        if (hwnd != IntPtr.Zero && (result == WAIT_OBJECT_0 || result == WAIT_ABANDONED))
            ShowWindow(hwnd, SW_SHOW);
        return result;
    }
#endif

    private static void ExitDuplicate(string reason)
    {
        Debug.Log($"[{nameof(SingleInstanceGuard)}] {reason} — 이 실행은 끝냅니다.");
        // 아직 아무 씬도 불러오지 않았다. Application.Quit은 프레임 끝까지 미뤄져 첫 씬의 Awake(저장 파일 읽기)가
        // 돌아 버리므로, 저장할 것이 없는 지금 프로세스를 바로 끝낸다.
        System.Diagnostics.Process.GetCurrentProcess().Kill();
    }
}
