using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>다시 실행을 요청한 결과.</summary>
public enum ElevatedRelaunchResult
{
    /// <summary>관리자 권한 실행 파일이 떴다. 부른 쪽은 지금 실행을 끝내야 한다.</summary>
    Launched,

    /// <summary>사용자가 UAC 창에서 거절했다. 지금 실행은 일반 권한 그대로 계속된다.</summary>
    Declined,

    /// <summary>다시 실행할 수 없는 상황(에디터, 실행 파일 경로를 못 읽음, 그 밖의 OS 오류)이다.</summary>
    Unavailable,
}

/// <summary>
/// 이 프로세스가 관리자 권한(UAC로 올라간 권한)으로 도는지 알려 주고, 관리자 권한으로 다시 실행한다.
///
/// 관리자 권한으로 도는 게임이 앞에 있으면 Windows는 일반 권한 프로세스의 LL 훅에 입력을 넘기지 않는다
/// (UIPI, 사용자 인터페이스 권한 격리). 그래서 그런 게임을 하는 동안에도 입력을 세려면 이 게임도 관리자 권한이어야 한다.
///
/// 언제 다시 실행할지는 모른다 — 그 판단(관리자 모드 설정)은 게임 쪽 적용자가 한다.
/// 다시 실행한 새 프로세스는 <see cref="SingleInstanceGuard"/>가 지금 프로세스가 끝날 때까지 기다리게 한다.
/// 그래서 부른 쪽은 <see cref="ElevatedRelaunchResult.Launched"/>를 받으면 평소처럼 종료(저장 포함)하면 된다.
///
/// 빌드 전용 — 에디터에서는 다시 실행하지 않는다(Unity.exe를 다시 띄우면 안 된다).
/// </summary>
public static class ProcessElevation
{
    /// <summary>관리자 권한으로 다시 실행한 프로세스에 붙이는 인자. <see cref="SingleInstanceGuard"/>가 읽는다.</summary>
    public const string RelaunchArgument = "--cozy-elevated-relaunch";

    private const uint TOKEN_QUERY = 0x0008;
    private const int TokenElevation = 20;
    private const int ERROR_CANCELLED = 1223;
    private const uint SEE_MASK_NOASYNC = 0x00000100;
    private const int SW_SHOWNORMAL = 1;

#if !UNITY_EDITOR
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHELLEXECUTEINFO
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public string lpVerb;
        public string lpFile;
        public string lpParameters;
        public string lpDirectory;
        public int nShow;
        public IntPtr hInstApp;
        public IntPtr lpIDList;
        public string lpClass;
        public IntPtr hkeyClass;
        public uint dwHotKey;
        public IntPtr hIconOrMonitor;
        public IntPtr hProcess;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr token,
        int infoClass,
        out int info,
        int length,
        out int returnLength
    );

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO info);
#endif

    private static bool? _isElevated;

    /// <summary>
    /// 이 프로세스가 관리자 권한으로 도는가. 실행 중에는 바뀌지 않으므로 처음 한 번만 OS에 묻는다.
    /// 에디터에서는 늘 false다(Win32를 부르지 않는다).
    /// </summary>
    public static bool IsElevated
    {
        get
        {
            if (_isElevated == null)
                _isElevated = QueryElevation();
            return _isElevated.Value;
        }
    }

    private static bool QueryElevation()
    {
#if UNITY_EDITOR
        return false;
#else
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, out IntPtr token))
            return false;
        try
        {
            return GetTokenInformation(token, TokenElevation, out int elevated, sizeof(int), out _) && elevated != 0;
        }
        finally
        {
            CloseHandle(token);
        }
#endif
    }

    /// <summary>
    /// 지금 실행 파일을 관리자 권한으로 새로 띄운다. UAC 창이 뜨고, 사용자가 답할 때까지 돌아오지 않는다.
    /// 지금 프로세스는 끝내지 않는다 — <see cref="ElevatedRelaunchResult.Launched"/>면 부른 쪽이 종료한다.
    /// </summary>
    public static ElevatedRelaunchResult RelaunchElevated()
    {
#if UNITY_EDITOR
        return ElevatedRelaunchResult.Unavailable;
#else
        string exePath;
        try
        {
            exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[{nameof(ProcessElevation)}] 실행 파일 경로를 읽지 못함: {e.Message}");
            return ElevatedRelaunchResult.Unavailable;
        }

        var info = new SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
            fMask = SEE_MASK_NOASYNC,
            lpVerb = "runas",
            lpFile = exePath,
            lpParameters = RelaunchArgument,
            lpDirectory = System.IO.Path.GetDirectoryName(exePath),
            nShow = SW_SHOWNORMAL,
        };
        if (ShellExecuteEx(ref info))
            return ElevatedRelaunchResult.Launched;

        int error = Marshal.GetLastWin32Error();
        if (error == ERROR_CANCELLED)
            return ElevatedRelaunchResult.Declined;
        Debug.LogWarning($"[{nameof(ProcessElevation)}] 관리자 권한으로 다시 실행하지 못함 (오류 {error})");
        return ElevatedRelaunchResult.Unavailable;
#endif
    }
}
