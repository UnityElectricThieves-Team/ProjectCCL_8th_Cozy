using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Threading.Tasks;
using Debug = UnityEngine.Debug;

/// <summary>
/// Windows 로그인 시 이 게임을 관리자 권한으로 띄우는 작업 스케줄러 작업을 등록·해제한다.
///
/// 시작 프로그램 레지스트리(<see cref="StartupRegistration"/>)로 띄운 프로그램은 관리자 권한을 받을 수 없다 —
/// Windows가 로그인할 때 UAC 창을 띄우지 않고 그 항목을 건너뛴다. 작업 스케줄러의 "가장 높은 권한으로 실행" 작업은
/// UAC 창 없이 관리자 권한으로 띄울 수 있다. 그 작업을 만들고 지우는 데는 관리자 권한이 필요하므로,
/// 부르는 쪽은 관리자 권한으로 도는 중일 때만 <see cref="Register"/>를 부른다. <see cref="Unregister"/>는 권한이 없으면
/// 실패할 수 있고, 그때는 경고만 남긴다.
///
/// 작업은 Windows에 들어 있는 schtasks.exe에 XML을 넘겨 만든다. 로그인 트리거, 실행 시간 제한 없음, 배터리여도 실행,
/// 보통 우선순위를 걸어야 해서 명령줄 인자만으로는 부족하다(기본값은 3일 뒤 강제 종료·배터리면 실행 안 함·낮은 우선순위다).
///
/// schtasks는 한 번에 수백 ms 걸리므로 메인 스레드에서 기다리지 않고 백그라운드에서 차례로 돈다.
/// 등록과 해제를 연달아 불러도 부른 순서대로 처리된다.
///
/// 언제 부를지는 모른다 — 그 판단은 게임 쪽 적용자가 한다. 빌드 전용 — 에디터에서는 아무것도 하지 않는다.
/// </summary>
public static class ElevatedStartupTask
{
    private static readonly object Gate = new object();
    private static Task _last = Task.CompletedTask;

    // 작업 스케줄러 목록에 보이는 이름. 작업 이름에는 ':'처럼 파일 이름에 못 쓰는 글자를 쓸 수 없어 바꿔 넣는다.
    private static string TaskName =>
        string.Join("_", UnityEngine.Application.productName.Split(Path.GetInvalidFileNameChars()));

    /// <summary>지금 실행 파일을 로그인 때 관리자 권한으로 띄우는 작업을 만든다. 이미 있으면 지금 경로로 덮어쓴다.</summary>
    public static void Register()
    {
#if !UNITY_EDITOR
        string exePath = Process.GetCurrentProcess().MainModule.FileName;
        string user = Environment.UserDomainName + "\\" + Environment.UserName;
        string xml = BuildTaskXml(exePath, user);
        string name = TaskName;
        Enqueue(() =>
        {
            RegisterNow(name, xml);
            DeleteNow(GameDataPaths.LegacyProductName);
        });
#endif
    }

    /// <summary>작업을 지운다. 없어도 괜찮다.</summary>
    public static void Unregister()
    {
#if !UNITY_EDITOR
        string name = TaskName;
        Enqueue(() =>
        {
            DeleteNow(name);
            DeleteNow(GameDataPaths.LegacyProductName);
        });
#endif
    }

    private static void DeleteNow(string name) => RunSchtasks(name, $"/Delete /TN \"{name}\" /F", ignoreMissing: true);

    private static void Enqueue(Action work)
    {
        lock (Gate)
            _last = _last.ContinueWith(_ => work(), TaskScheduler.Default);
    }

    private static void RegisterNow(string name, string xml)
    {
        string xmlPath = Path.Combine(Path.GetTempPath(), "ProjectCozy_StartupTask.xml");
        try
        {
            // schtasks는 UTF-16(BOM 포함) XML만 읽는다.
            File.WriteAllText(xmlPath, xml, System.Text.Encoding.Unicode);
            RunSchtasks(name, $"/Create /TN \"{name}\" /XML \"{xmlPath}\" /F", ignoreMissing: false);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[{nameof(ElevatedStartupTask)}] 작업 등록 실패: {e.Message}");
        }
        finally
        {
            try
            {
                File.Delete(xmlPath);
            }
            catch (Exception)
            {
                // 임시 파일이 남아도 동작에는 상관없다.
            }
        }
    }

    private static void RunSchtasks(string name, string arguments, bool ignoreMissing)
    {
        try
        {
            var info = new ProcessStartInfo("schtasks.exe", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(info);
            string error = process.StandardError.ReadToEnd();
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            // 지울 작업이 없으면 오류로 끝난다. 해제는 "없어도 괜찮다"이므로 그 경우는 넘긴다.
            if (process.ExitCode != 0 && !(ignoreMissing && !TaskExists(name)))
                Debug.LogWarning(
                    $"[{nameof(ElevatedStartupTask)}] schtasks {arguments} 실패 (코드 {process.ExitCode}): {error.Trim()}"
                );
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[{nameof(ElevatedStartupTask)}] schtasks 실행 실패: {e.Message}");
        }
    }

    // 백그라운드 스레드에서 불리므로 Unity API(Application.productName)를 읽지 않고 이름을 받는다.
    private static bool TaskExists(string name)
    {
        var info = new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{name}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(info);
        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0;
    }

    private static string BuildTaskXml(string exePath, string user)
    {
        string exe = SecurityElement.Escape(exePath);
        string dir = SecurityElement.Escape(Path.GetDirectoryName(exePath));
        string userId = SecurityElement.Escape(user);
        // Priority 5는 보통 우선순위다(기본값 7은 '보통 이하'라 게임이 느려진다).
        // MultipleInstancesPolicy는 이미 떠 있으면 새로 띄우지 않는다 — 한 번 더 막는 것은 SingleInstanceGuard가 한다.
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n"
            + "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n"
            + "  <Triggers>\n"
            + "    <LogonTrigger>\n"
            + "      <Enabled>true</Enabled>\n"
            + $"      <UserId>{userId}</UserId>\n"
            + "    </LogonTrigger>\n"
            + "  </Triggers>\n"
            + "  <Principals>\n"
            + "    <Principal id=\"Author\">\n"
            + $"      <UserId>{userId}</UserId>\n"
            + "      <LogonType>InteractiveToken</LogonType>\n"
            + "      <RunLevel>HighestAvailable</RunLevel>\n"
            + "    </Principal>\n"
            + "  </Principals>\n"
            + "  <Settings>\n"
            + "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\n"
            + "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\n"
            + "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\n"
            + "    <AllowHardTerminate>true</AllowHardTerminate>\n"
            + "    <StartWhenAvailable>false</StartWhenAvailable>\n"
            + "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\n"
            + "    <IdleSettings>\n"
            + "      <StopOnIdleEnd>false</StopOnIdleEnd>\n"
            + "      <RestartOnIdle>false</RestartOnIdle>\n"
            + "    </IdleSettings>\n"
            + "    <AllowStartOnDemand>true</AllowStartOnDemand>\n"
            + "    <Enabled>true</Enabled>\n"
            + "    <Hidden>false</Hidden>\n"
            + "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\n"
            + "    <WakeToRun>false</WakeToRun>\n"
            + "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\n"
            + "    <Priority>5</Priority>\n"
            + "  </Settings>\n"
            + "  <Actions Context=\"Author\">\n"
            + "    <Exec>\n"
            + $"      <Command>\"{exe}\"</Command>\n"
            + $"      <WorkingDirectory>{dir}</WorkingDirectory>\n"
            + "    </Exec>\n"
            + "  </Actions>\n"
            + "</Task>\n";
    }
}
