using UnityEngine;

public class PerformanceSettings : MonoBehaviour
{
    [Header("General")]
    [SerializeField]
    private bool _disableVSync = true;

    [Header("Frame Rate")]
    [SerializeField]
    private int _foregroundTargetFps = 60;

    [SerializeField]
    private int _backgroundTargetFps = 30;

    // 앞에 있는지 다시 확인하는 간격(초). 한 번도 앞에 나온 적 없는 창은 앞으로 나와도 OnApplicationFocus가 온다는 보장이 없어 직접 묻는다.
    private const float RecheckInterval = 0.5f;

    private float _recheckTimer;

    private void Awake()
    {
        Application.runInBackground = true;

        if (_disableVSync)
        {
            QualitySettings.vSyncCount = 0;
        }

        ApplyTargetFps();
    }

    private void OnApplicationFocus(bool hasFocus) => ApplyTargetFps();

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void Update()
    {
        _recheckTimer += Time.unscaledDeltaTime;
        if (_recheckTimer < RecheckInterval)
            return;
        _recheckTimer = 0f;
        ApplyTargetFps();
    }

    private void ApplyTargetFps()
    {
        int target = Mathf.Max(15, GameForeground.IsInFront ? _foregroundTargetFps : _backgroundTargetFps);
        if (Application.targetFrameRate != target)
            Application.targetFrameRate = target;
    }
}
