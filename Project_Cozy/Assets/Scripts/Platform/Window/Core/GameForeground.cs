using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// 게임 창이 지금 앞에 있는지 알려 준다. <c>Application.isFocused</c>만 보면 안 되는 곳(창 밖 입력, 프레임 정책)이 쓴다.
///
/// 켜진 뒤 한 번도 앞에 나온 적이 없는 창은 <c>isFocused</c>가 true로 남는다(자동 실행 등). 그래서 true일 때는 실제로 앞에 있는 창이
/// 이 프로세스의 것인지 OS에 한 번 더 묻는다. false는 그대로 믿는다. 이유는 .claude/rules/unity/platform.md.
/// 메인 스레드에서만 부른다.
/// </summary>
public static class GameForeground
{
#if !UNITY_EDITOR
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentProcessId();
#endif

    /// <summary>게임 창이 앞에 있는가. 에디터에서는 <c>Application.isFocused</c> 그대로다.</summary>
    public static bool IsInFront
    {
        get
        {
            if (!Application.isFocused)
                return false;

#if UNITY_EDITOR
            return true;
#else
            // 앞 창이 바뀌는 순간에는 비어 있을 수 있다. 그때는 isFocused를 따른다.
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return true;

            GetWindowThreadProcessId(foreground, out uint processId);
            return processId == GetCurrentProcessId();
#endif
        }
    }
}
