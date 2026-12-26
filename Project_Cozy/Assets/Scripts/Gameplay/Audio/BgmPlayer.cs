using System;
using UnityEngine;

/// <summary>
/// 유저 설정(<see cref="SettingsManager"/>)에서 고른 배경음악을 튼다. 곡을 골랐으면 그 곡을 되풀이하고,
/// 무작위(<see cref="BgmCatalog.RandomId"/>)를 골랐으면 한 곡이 끝날 때마다 다른 곡으로 넘어간다. 설정을 들고 있지도 저장하지도 않는다.
/// 읽어서 적용만 한다.
///
/// 볼륨·음소거는 여기서 다루지 않는다 — 이 컴포넌트의 AudioSource는 믹서의 Music 그룹으로 출력하고,
/// 그룹 볼륨은 <see cref="AudioVolumeApplier"/>가 건다.
///
/// 같은 GameObject의 AudioSource를 쓴다(Play On Awake 끔). 반복 여부(loop)는 고른 항목에 따라 여기서 건다.
/// </summary>
[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public sealed class BgmPlayer : MonoBehaviour
{
    [SerializeField]
    private BgmCatalog _catalog;

    // 무작위 재생에서 곡이 끝났는지 보는 간격(초). 매 프레임 볼 필요가 없고,
    // 오디오 장치가 없어 재생이 바로 멈추는 PC에서 매 프레임 곡을 새로 여는 일도 막는다.
    private const float EndCheckInterval = 1f;

    private AudioSource _source;
    private SettingsManager _settings;
    private BgmCatalog.Entry _current; // 설정에서 고른 항목. 곡이거나 무작위다

    /// <summary>지금 흘러나오는 곡. 무작위를 골랐어도 실제로 튼 곡이다. 트는 곡이 없으면 null.</summary>
    public BgmCatalog.Entry NowPlaying { get; private set; }

    /// <summary><see cref="NowPlaying"/>이 바뀐 직후 울린다.</summary>
    public event Action NowPlayingChanged;

    private void Awake() => _source = GetComponent<AudioSource>();

    private void Start()
    {
        _settings = SettingsManager.Instance;
        if (_settings == null)
        {
            Debug.LogWarning($"[{nameof(BgmPlayer)}] SettingsManager 없음 — 배경음악을 재생하지 않습니다.", this);
            return;
        }

        ApplyTrack();
        _settings.Changed += ApplyTrack;
    }

    private void OnDestroy()
    {
        if (_settings != null)
            _settings.Changed -= ApplyTrack;
    }

    /// <summary>
    /// 고른 곡이 실제로 바뀐 때만 교체해 처음부터 튼다. 저장값이 아니라 목록에서 찾은 곡끼리 비교한다 —
    /// 저장값 ""(첫 곡)에서 드롭다운으로 첫 곡을 고르면 값은 바뀌지만 같은 곡이라 다시 틀면 안 된다.
    /// Changed는 어느 설정이 바뀌어도 울리므로 이 비교가 곡과 무관한 변경도 걸러 낸다.
    /// </summary>
    private void ApplyTrack()
    {
        var entry = _catalog != null ? _catalog.Resolve(_settings.BgmTrackId) : null;
        if (entry == _current)
            return;
        _current = entry;
        CancelInvoke(nameof(PlayNextWhenEnded));

        if (entry != null && entry.id == BgmCatalog.RandomId)
        {
            PlayRandom();
            InvokeRepeating(nameof(PlayNextWhenEnded), EndCheckInterval, EndCheckInterval);
            return;
        }

        if (entry == null || entry.clip == null)
        {
            Play(null, loop: false);
            return;
        }
        Play(entry, loop: true);
    }

    private void PlayNextWhenEnded()
    {
        if (!_source.isPlaying)
            PlayRandom();
    }

    private void PlayRandom() => Play(_catalog.PickRandom(NowPlaying), loop: false);

    // track이 null이면 멈춘다.
    private void Play(BgmCatalog.Entry track, bool loop)
    {
        _source.Stop();
        _source.loop = loop;
        _source.clip = track?.clip;
        if (track != null)
            _source.Play();

        if (track == NowPlaying)
            return;
        NowPlaying = track;
        NowPlayingChanged?.Invoke();
    }
}
