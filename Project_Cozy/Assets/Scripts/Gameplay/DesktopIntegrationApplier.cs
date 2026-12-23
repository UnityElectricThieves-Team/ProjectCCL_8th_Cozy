using UnityEngine;

/// <summary>
/// 유저 설정 중 OS와 맞닿는 것(항상 위, 자동 실행, 관리자 모드의 관리자 권한)을 실제로 건다. 설정을 들고 있지도 저장하지도 않는다.
/// <see cref="BgmPlayer"/>처럼 <see cref="SettingsManager"/>를 읽어 적용만 한다.
///
/// Platform 쪽(<see cref="WindowManager"/>, <see cref="StartupRegistration"/>, <see cref="ElevatedStartupTask"/>,
/// <see cref="ProcessElevation"/>)은 게임 설정을 모르므로 언제 무엇을 걸지는 여기서 정한다.
///
/// <see cref="SettingsManager.Changed"/>는 어느 설정이 바뀌어도 울린다. 그래서 마지막으로 건 값과 다를 때만 OS를 부른다 —
/// 언어 하나 바꿀 때마다 창 순서를 다시 잡거나 레지스트리를 쓰지 않게.
///
/// 관리자 모드: 켜져 있는데 관리자 권한이 아니면 관리자 권한으로 다시 실행한다(UAC 창). 시작할 때와, 실행 중에 켤 때 그렇다.
/// 실행 중에 켤 때 UAC를 거절하면 설정을 다시 끈다 — 사용자가 방금 고른 것을 거절했으므로.
/// 시작할 때 거절하면 설정은 그대로 두고 일반 권한으로 계속 돈다(다음 실행에 다시 묻는다).
/// 끌 때는 지금 실행을 일반 권한으로 내리지 않는다 — 다음 실행부터 일반 권한이다(안내는 설정 패널이 띄운다).
///
/// 자동 실행: 시작할 때 설정값대로 한 번 맞추고, 자동 실행이나 관리자 모드가 바뀔 때마다 다시 맞춘다.
/// - 관리자 모드가 꺼져 있으면 시작 프로그램 레지스트리를 쓴다.
/// - 관리자 모드가 켜져 있으면 작업 스케줄러 작업을 쓴다. 레지스트리로 띄운 프로그램은 로그인 때 관리자 권한을 받지 못한다.
///   작업을 만드는 데 관리자 권한이 필요하므로, 관리자 권한이 아니면(UAC를 거절했으면) 레지스트리로 띄우고 시작할 때 다시 묻는다.
/// 켜져 있으면 지금 실행 파일 경로로 덮어써서, 게임 폴더를 옮겨도 다음 부팅에 새 경로로 뜬다.
/// 빌드 폴더를 여러 개 번갈아 실행하면 마지막에 켠 쪽이 등록된다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DesktopIntegrationApplier : MonoBehaviour
{
    [SerializeField, Tooltip("비우면 씬에서 찾는다.")]
    private WindowManager _windowManager;

    private SettingsManager _settings;
    private bool _appliedTopmost;
    private bool _appliedAdministratorMode;
    private bool _appliedAutoStart;
    private bool _autoStartUsesAdministratorMode;

    // WindowManager가 HWND를 Awake에서 잡으므로, 첫 적용은 모든 Awake가 끝난 Start에서 한다.
    private void Start()
    {
        _settings = SettingsManager.Instance;
        if (_settings == null)
        {
            Debug.LogWarning(
                $"[{nameof(DesktopIntegrationApplier)}] SettingsManager 없음 — 항상 위·자동 실행·관리자 모드 설정을 적용하지 않습니다.",
                this
            );
            return;
        }
        if (_windowManager == null)
            _windowManager = FindFirstObjectByType<WindowManager>();

        ApplyTopmost();

        _appliedAdministratorMode = _settings.AdministratorMode;
        if (_appliedAdministratorMode && !ProcessElevation.IsElevated)
        {
            // 거절하면 설정은 두고 일반 권한으로 계속 돈다.
            if (ProcessElevation.RelaunchElevated() == ElevatedRelaunchResult.Launched)
            {
                Application.Quit();
                return;
            }
        }

        ApplyAutoStart();
        _settings.Changed += OnSettingsChanged;
    }

    private void OnDestroy()
    {
        if (_settings != null)
            _settings.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged()
    {
        if (_settings.AlwaysOnTop != _appliedTopmost)
            ApplyTopmost();
        if (_settings.AdministratorMode != _appliedAdministratorMode && ApplyAdministratorMode())
            return;
        if (_settings.AutoStart != _appliedAutoStart || _settings.AdministratorMode != _autoStartUsesAdministratorMode)
            ApplyAutoStart();
    }

    private void ApplyTopmost()
    {
        _appliedTopmost = _settings.AlwaysOnTop;
        if (_windowManager != null)
            _windowManager.SetTopmost(_appliedTopmost);
    }

    // 지금 실행을 끝내거나 설정을 되돌려서 이번 알림의 나머지를 건너뛰어야 하면 true.
    private bool ApplyAdministratorMode()
    {
        _appliedAdministratorMode = _settings.AdministratorMode;
        if (!_appliedAdministratorMode || ProcessElevation.IsElevated)
            return false;

        switch (ProcessElevation.RelaunchElevated())
        {
            case ElevatedRelaunchResult.Launched:
                // 설정은 이미 파일에 있다. 나머지 저장은 각 시스템의 종료 처리가 한다.
                Application.Quit();
                return true;
            case ElevatedRelaunchResult.Declined:
                // 되돌리면 Changed가 다시 울려 그 안에서 자동 실행까지 맞춘다.
                _settings.AdministratorMode = false;
                return true;
            default:
                // 에디터이거나 OS가 거부했다. 설정은 두고 일반 권한으로 돈다.
                return false;
        }
    }

    private void ApplyAutoStart()
    {
        _appliedAutoStart = _settings.AutoStart;
        _autoStartUsesAdministratorMode = _settings.AdministratorMode;

        if (!_appliedAutoStart)
        {
            StartupRegistration.Unregister();
            ElevatedStartupTask.Unregister();
        }
        else if (!_autoStartUsesAdministratorMode)
        {
            StartupRegistration.Register();
            ElevatedStartupTask.Unregister();
        }
        else if (ProcessElevation.IsElevated)
        {
            ElevatedStartupTask.Register();
            StartupRegistration.Unregister();
        }
        else
        {
            // 작업을 만들 권한이 없다. 레지스트리로 띄우면 시작할 때 다시 UAC를 묻는다.
            // 예전에 만든 작업이 남아 있으면 로그인 때 둘 다 뜨지만, SingleInstanceGuard가 하나만 남긴다.
            StartupRegistration.Register();
        }
    }
}
