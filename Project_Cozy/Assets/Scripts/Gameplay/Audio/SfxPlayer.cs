using UnityEngine;

/// <summary>
/// 효과음을 내는 단 한 곳. 부르는 쪽은 <see cref="Play"/>에 <see cref="SfxCue"/>만 넘긴다.
///
/// 볼륨·음소거는 여기서 다루지 않는다 — 이 컴포넌트의 AudioSource는 믹서의 SFX 그룹으로 출력하고,
/// 그룹 볼륨은 <see cref="AudioVolumeApplier"/>가 건다.
///
/// 같은 GameObject의 AudioSource 하나로 PlayOneShot한다(Play On Awake 끔, 2D).
/// 씬 단일 인스턴스(Singleton). <see cref="HeartSystem"/>과 같은 패턴.
/// </summary>
[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public sealed class SfxPlayer : MonoBehaviour
{
    public static SfxPlayer Instance { get; private set; }

    [Header("Clips — SfxCue 값마다 하나")]
    [SerializeField]
    private AudioClip _click;

    [SerializeField]
    private AudioClip _confirm;

    [SerializeField, Tooltip("쓰담(친밀도 클릭). 기획이 단순 버전으로 정하면 이 칸만 바꾼다.")]
    private AudioClip _pet;

    [SerializeField]
    private AudioClip _readyHover;

    [SerializeField]
    private AudioClip _unlockAppear;

    [SerializeField]
    private AudioClip _humanTransform;

    private AudioSource _source;

    // 호버음이 마지막으로 시작된 시각. 아직 울리는 동안에는 다시 내지 않는다.
    // 0으로 두면 켠 뒤 처음 클립 길이만큼 호버음이 막히므로 음의 무한대에서 시작한다.
    private float _readyHoverStartedAt = float.NegativeInfinity;

    // 빈 칸 경고를 한 번만 하려는 표시. static이면 도메인 리로드 없는 Play에서 다음 Play까지 남으므로 인스턴스에 둔다.
    private bool _warnedMissingClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        _source = GetComponent<AudioSource>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>효과음을 낸다. SfxPlayer가 없는 씬(테스트 씬 등)에서는 아무것도 하지 않는다.</summary>
    public static void Play(SfxCue cue)
    {
        if (Instance != null)
            Instance.PlayCue(cue);
    }

    private void PlayCue(SfxCue cue)
    {
        AudioClip clip = ClipFor(cue);
        if (clip == null)
        {
            if (!_warnedMissingClip)
            {
                _warnedMissingClip = true;
                Debug.LogWarning($"[{nameof(SfxPlayer)}] {cue} 칸이 비어 있어 소리를 내지 않습니다.", this);
            }
            return;
        }

        if (cue == SfxCue.ReadyHover)
        {
            // 3초짜리 소리가 들락날락마다 겹쳐 쌓이지 않게 한다.
            float now = Time.unscaledTime;
            if (now - _readyHoverStartedAt < clip.length)
                return;
            _readyHoverStartedAt = now;
        }

        _source.PlayOneShot(clip);
    }

    private AudioClip ClipFor(SfxCue cue) =>
        cue switch
        {
            SfxCue.Click => _click,
            SfxCue.Confirm => _confirm,
            SfxCue.Pet => _pet,
            SfxCue.ReadyHover => _readyHover,
            SfxCue.UnlockAppear => _unlockAppear,
            SfxCue.HumanTransform => _humanTransform,
            _ => null,
        };
}
