using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 옵션 패널 내용물(Content)의 두뇌. Figma의 '옵션 - 일반 / 그래픽 / 소리' 세 프레임이
/// 한 패널의 탭 세 개에 대응한다 — 탭을 누르면 해당 내용 루트만 켜고 나머지는 끈다.
///
/// 탭 전환 방식과 활성/비활성 색은 <see cref="ShopPanelContentController"/>와 같은 규칙을 따른다.
/// 다만 상점과 달리 항목이 고정이라 행을 만들어 넣지 않고, 미리 배치된 루트를 켜고 끄기만 한다.
///
/// 일반 탭과 소리 탭의 설정 컨트롤은 <see cref="SettingsManager"/>와 양방향으로 맞춘다.
/// - 컨트롤 → 매니저: 각 컨트롤의 OnValueChanged에 인스펙터로 건 <c>On*Changed</c> 메서드가 값을 넘긴다.
/// - 매니저 → 컨트롤: 시작 시와 매니저의 <see cref="SettingsManager.Changed"/> 때 <see cref="RefreshControls"/>가 값을 밀어넣는다.
/// 밀어넣을 때 되돌아오는 알림은 매니저 setter가 같은 값을 무시하므로 저장이나 재귀를 일으키지 않는다.
///
/// <c>Area_Content</c>에 붙는다. 패널은 CanvasGroup으로 숨기므로(SetActive 아님) 이 컴포넌트는 계속 살아 있다.
/// 그래서 다시 열 때 <see cref="OnEnable"/>은 불리지 않는다. 대신 패널이 닫힐 때(<see cref="UIPanel.Closed"/>) 일반 탭으로 돌려 두어,
/// 다시 열면 늘 일반 탭이 보인다.
/// </summary>
public sealed class SettingsPanelContentController : MonoBehaviour
{
    private enum SettingsTab
    {
        General,
        Graphics,
        Sound,
    }

    private const string GirlTransformBanMessageId = "UISettings.popup.girl_transform_ban";
    private const string QuitMessageId = "UISettings.popup.quit";
    private const string ResetGameMessageId = "UISettings.popup.reset_game";
    private const string DemoLockedMessageId = "UIDemo.locked_notice";
    private const string AdministratorModeOffMessageId = "UISettings.popup.admin_mode_off";

    [Header("탭 배경 이미지")]
    [Tooltip("활성/비활성 그림을 바꿔 낄 탭 배경 이미지. 탭 글자는 이 이미지의 자식에서 찾는다.")]
    [SerializeField]
    private Image _generalTabImage;

    [SerializeField]
    private Image _graphicsTabImage;

    [SerializeField]
    private Image _soundTabImage;

    [Tooltip("켜진 탭 그림(아래 테두리가 열려 본문 칸과 이어짐)과 꺼진 탭 그림.")]
    [SerializeField]
    private Sprite _activeTabSprite;

    [SerializeField]
    private Sprite _inactiveTabSprite;

    [Header("탭별 내용 루트")]
    [SerializeField]
    private GameObject _generalRoot;

    [SerializeField]
    private GameObject _graphicsRoot;

    [SerializeField]
    private GameObject _soundRoot;

    [Tooltip(
        "하단 영역 안의 그래픽 탭 전용 묶음([저장]·[초기화]·안내 문구). 하단 영역은 세 탭이 함께 써서 그래픽 탭에서만 켠다."
    )]
    [SerializeField]
    private GameObject _graphicsFooter;

    [Header("켜진 탭과 본문을 잇는 띠")]
    [Tooltip(
        "본문 칸의 위 테두리를 켜진 탭 폭만큼 덮는 띠. 본문 칸이 탭보다 나중에 그려져, 덮지 않으면 켜진 탭 아래에 선이 남는다."
    )]
    [SerializeField]
    private GameObject _generalTabOpening;

    [SerializeField]
    private GameObject _graphicsTabOpening;

    [SerializeField]
    private GameObject _soundTabOpening;

    [Header("일반 탭 컨트롤")]
    [Tooltip("저장된 값을 밀어넣을 대상. 컨트롤 → 매니저 방향은 각 컨트롤의 OnValueChanged에 인스펙터로 건다.")]
    [SerializeField]
    private Toggle _alwaysOnTopToggle;

    [SerializeField]
    private TMP_Dropdown _languageDropdown;

    [SerializeField]
    private TMP_Dropdown _spawnerCountVisibilityDropdown;

    [SerializeField]
    private TMP_Dropdown _affinityVisibilityDropdown;

    [SerializeField]
    private Toggle _autoStartToggle;

    [SerializeField]
    private Toggle _administratorModeToggle;

    [SerializeField]
    private Toggle _girlTransformBannedToggle;

    [SerializeField]
    private Toggle _particleEffectsToggle;

    [Tooltip("소녀 변신 가능 시 반짝임. 소녀 변신 금지가 켜져 있으면 고를 수 없게 흐려진다.")]
    [SerializeField]
    private TMP_Dropdown _readyGlowDropdown;

    [Tooltip("그 줄의 이름 글자. 고를 수 없는 동안 함께 흐려진다.")]
    [SerializeField]
    private TMP_Text _readyGlowRowLabel;

    [Header("그래픽 탭")]
    [Tooltip(
        "그래픽 탭 내용 루트에 붙은 컨트롤러. 저장하지 않은 그래픽 변경이 있으면 패널 닫기·탭 이동 전에 물어본다."
    )]
    [SerializeField]
    private GraphicsTabController _graphicsTab;

    [Header("소리 탭 컨트롤")]
    [Tooltip(
        "볼륨 슬라이더는 OnValueChanged에 On*VolumeChanged를, Slider 오브젝트의 SliderReleaseEvent에 OnVolumeReleased를 건다."
    )]
    [SerializeField]
    private Slider _masterVolumeSlider;

    [SerializeField]
    private Slider _musicVolumeSlider;

    [SerializeField]
    private Slider _sfxVolumeSlider;

    [SerializeField]
    private Toggle _mutedToggle;

    [SerializeField]
    private TMP_Dropdown _bgmTrackDropdown;

    [Tooltip("배경음악 드롭다운의 옵션을 채울 곡 목록. 시작할 때 이 목록의 순서·이름으로 옵션을 만든다.")]
    [SerializeField]
    private BgmCatalog _bgmCatalog;

    // Figma 탭 글자색: 켜짐 #624315, 꺼짐은 같은 색의 50% 투명.
    // 반투명은 빌드에서 바탕화면이 비치므로, 꺼진 탭 바탕(#F9F2C0)에 미리 섞은 불투명 색(#AE9A6A)을 쓴다.
    private static readonly Color ActiveTabText = new Color32(0x62, 0x43, 0x15, 0xFF);
    private static readonly Color InactiveTabText = new Color32(0xAE, 0x9A, 0x6A, 0xFF);

    // 카운트 표기 드롭다운의 옵션 문구. CountVisibility 순서와 같아야 한다.
    private static readonly string[] CountVisibilityOptionIds =
    {
        "UISettings.option.count_always",
        "UISettings.option.count_autohide",
        "UISettings.option.count_hidden",
    };

    // 변신 가능 반짝임 드롭다운에 보이는 순서. 저장 번호(ReadyGlowMode)의 순서와 다르다. 아래 문구와 짝이 맞아야 한다.
    private static readonly ReadyGlowMode[] ReadyGlowOptionModes =
    {
        ReadyGlowMode.UntilTransformed,
        ReadyGlowMode.OnHover,
        ReadyGlowMode.ForTenSeconds,
        ReadyGlowMode.Off,
    };
    private static readonly string[] ReadyGlowOptionIds =
    {
        "UISettings.option.ready_glow_until_transform",
        "UISettings.option.ready_glow_hover",
        "UISettings.option.ready_glow_ten_seconds",
        "UISettings.option.ready_glow_off",
    };

    // 고를 수 없는 줄의 글자색. 줄 이름은 밝은 패널 위, 고른 값은 어두워진 나무판 위라 따로 둔다.
    // 불투명 색이다 — 반투명은 바탕화면이 비친다(ui-panels.md).
    private static readonly Color DisabledRowText = new Color32(0xAE, 0x9A, 0x6A, 0xFF);
    private static readonly Color DisabledCaptionText = new Color32(0xE6, 0xCF, 0xA6, 0xFF);
    private Color _readyGlowLabelColor;
    private Color _readyGlowCaptionColor;

    // 무작위 재생 중 닫힌 드롭다운에 보일 글자. {0}은 고른 항목 이름, {1}은 지금 나오는 곡 이름.
    // 항목 이름·곡 이름과 한 줄로 이어지는 글자라, 그 둘처럼 번역하지 않는다(audio.md).
    private const string NowPlayingFormat = "{0}. Now Playing: {1}";

    private SettingsTab _tab = SettingsTab.General;
    private SettingsManager _settings;
    private LocalizationManager _localization;
    private UIPanel _panel;
    private BgmPlayer _bgmPlayer;
    private TMP_Text _bgmCaption; // 닫힌 배경음악 드롭다운의 글자

    private void OnEnable() => SetTab(_tab); // 다시 열릴 때 현재 탭으로 복원

    // 매니저는 실행 순서 -100의 Awake에서 로드를 끝내므로, Start에서는 값이 준비되어 있다.
    private void Start()
    {
        // 드롭다운 옵션은 LocalizedText를 붙일 수 없는 곳이라 여기서 채운다. 언어 드롭다운은 번역하지 않는다.
        RefreshOptionLabels();
        _localization = LocalizationManager.Instance;
        if (_localization != null)
            _localization.LanguageChanged += RefreshOptionLabels;
        if (_readyGlowRowLabel != null)
            _readyGlowLabelColor = _readyGlowRowLabel.color;
        if (_readyGlowDropdown != null)
            _readyGlowCaptionColor = _readyGlowDropdown.captionText.color;

        // 첫 RefreshControls보다 먼저 만들어야 저장된 곡 위치가 옵션 수에 잘리지 않는다.
        BuildBgmTrackOptions();
        // 프리팹은 씬의 재생기를 참조할 수 없어 한 번만 찾는다.
        _bgmPlayer = FindFirstObjectByType<BgmPlayer>();
        if (_bgmPlayer != null)
            _bgmPlayer.NowPlayingChanged += RefreshBgmCaption;

        // 저장하지 않은 그래픽 변경이 있으면 X·ESC·메뉴 버튼 어느 쪽으로 닫든 먼저 묻는다(UIManager.Close가 이 질문을 거친다).
        _panel = GetComponentInParent<UIPanel>();
        if (_panel != null)
        {
            _panel.CanClose = CanClosePanel;
            _panel.Closed += OnPanelClosed;
        }

        _settings = SettingsManager.Instance;
        if (_settings == null)
        {
            Debug.LogWarning(
                $"[{nameof(SettingsPanelContentController)}] SettingsManager 없음 — 설정이 저장·복원되지 않습니다.",
                this
            );
            return;
        }

        TakeOverBgmCaption();
        RefreshControls();
        _settings.Changed += RefreshControls;
    }

    private void OnDestroy()
    {
        if (_panel != null)
        {
            if (_panel.CanClose == CanClosePanel)
                _panel.CanClose = null;
            _panel.Closed -= OnPanelClosed;
        }
        if (_settings != null)
            _settings.Changed -= RefreshControls;
        if (_localization != null)
            _localization.LanguageChanged -= RefreshOptionLabels;
        if (_bgmPlayer != null)
            _bgmPlayer.NowPlayingChanged -= RefreshBgmCaption;
    }

    private void RefreshOptionLabels()
    {
        SetOptionLabels(_spawnerCountVisibilityDropdown, CountVisibilityOptionIds);
        SetOptionLabels(_affinityVisibilityDropdown, CountVisibilityOptionIds);
        SetOptionLabels(_readyGlowDropdown, ReadyGlowOptionIds);
    }

    /// <summary>
    /// 곡 목록(<see cref="BgmCatalog"/>)으로 배경음악 드롭다운 옵션을 만든다. 곡 목록이 이름·순서의 유일한 정본이라
    /// 프리팹의 Options에 무엇이 적혀 있든 덮는다 — 두 곳에 따로 적으면 순서가 어긋나 고른 이름과 나오는 곡이 달라진다.
    /// 곡 이름은 번역하지 않는 고유명사라 언어가 바뀌어도 다시 만들지 않는다(ClearOptions는 선택을 첫 항목으로 돌린다).
    /// </summary>
    private void BuildBgmTrackOptions()
    {
        if (_bgmTrackDropdown == null)
            return;
#if UNITY_EDITOR
        WarnIfBgmOptionsEdited();
#endif
        _bgmTrackDropdown.ClearOptions();
        int count = _bgmCatalog != null ? _bgmCatalog.Count : 0;
        for (int i = 0; i < count; i++)
            _bgmTrackDropdown.options.Add(new TMP_Dropdown.OptionData(_bgmCatalog[i].displayName));
        _bgmTrackDropdown.interactable = count > 0; // 곡이 없으면 고를 것도 없다
        _bgmTrackDropdown.RefreshShownValue();
    }

#if UNITY_EDITOR
    // 실행 중에는 BuildBgmTrackOptions가 채운 옵션이 있으므로 검사하지 않는다.
    // OnValidate는 이 컴포넌트가 바뀌거나 프리팹·씬을 불러올 때만 불려, 드롭다운 쪽을 고친 직후에는 안 불린다.
    // 그래서 실행 시작 때(BuildBgmTrackOptions가 지우기 직전)에도 같은 검사를 한다.
    private void OnValidate()
    {
        if (!Application.isPlaying)
            WarnIfBgmOptionsEdited();
    }

    // 배경음악 드롭다운의 Options를 인스펙터에서 고쳐도 실행할 때 곡 목록으로 덮어써진다. 헷갈리지 않게 알린다.
    private void WarnIfBgmOptionsEdited()
    {
        if (_bgmTrackDropdown == null || _bgmTrackDropdown.options.Count == 0)
            return;
        Debug.LogWarning(
            $"[{nameof(SettingsPanelContentController)}] 배경음악 드롭다운의 Options는 실행할 때 덮어써집니다. 곡 목록은 Assets/Audio/BgmCatalog에서 고치고, 여기 Options는 비워 두세요.",
            _bgmTrackDropdown
        );
    }
#endif

    private static void SetOptionLabels(TMP_Dropdown dropdown, string[] ids)
    {
        if (dropdown == null)
            return;
        var options = dropdown.options;
        for (int i = 0; i < options.Count && i < ids.Length; i++)
            options[i].text = LocalizationManager.Localize(ids[i]);
        // 닫힌 상태의 글자와, 펼칠 때 복제되는 항목 템플릿의 글자를 언어 폰트로 맞춘다.
        LocalizationManager.ApplyFont(dropdown.captionText);
        LocalizationManager.ApplyFont(dropdown.itemText);
        dropdown.RefreshShownValue(); // 닫힌 드롭다운에 보이는 선택 항목 글자도 다시 그린다
    }

    // ===== 컨트롤 → 매니저. 각 컨트롤의 OnValueChanged()에 인스펙터로 거는 진입점(동적 bool/int 인자). =====
    public void OnAlwaysOnTopChanged(bool on)
    {
        if (_settings != null)
            _settings.AlwaysOnTop = on;
    }

    public void OnLanguageChanged(int index)
    {
        // 드롭다운 옵션은 프리팹에, 태그 목록은 코드에 있어 개수가 어긋날 수 있다. 범위 밖이면 무시한다.
        if (_settings != null && index >= 0 && index < LanguageCodes.All.Length)
            _settings.Language = LanguageCodes.All[index];
    }

    public void OnSpawnerCountVisibilityChanged(int index)
    {
        if (_settings != null)
            _settings.SpawnerCountVisibility = (CountVisibility)index;
    }

    public void OnAffinityVisibilityChanged(int index)
    {
        if (_settings != null)
            _settings.AffinityVisibility = (CountVisibility)index;
    }

    public void OnReadyGlowChanged(int index)
    {
        // 드롭다운 옵션은 프리팹에, 순서는 코드에 있어 개수가 어긋날 수 있다. 범위 밖이면 무시한다.
        if (_settings != null && index >= 0 && index < ReadyGlowOptionModes.Length)
            _settings.ReadyGlowMode = ReadyGlowOptionModes[index];
    }

    public void OnAutoStartChanged(bool on)
    {
        if (_settings != null)
            _settings.AutoStart = on;
    }

    // 관리자 권한으로 도는 중에 끄면 지금 실행은 그대로 두고 다음 실행부터 일반 권한이라고 알린다.
    // 켤 때의 관리자 권한 다시 실행은 DesktopIntegrationApplier가 한다(설정 값을 구독하는 쪽).
    // 매니저 값과 같으면(RefreshControls가 밀어넣은 값) 아무것도 하지 않는다.
    public void OnAdministratorModeChanged(bool on)
    {
        if (_settings == null || on == _settings.AdministratorMode)
            return;
        _settings.AdministratorMode = on;
        if (!on && ProcessElevation.IsElevated && ConfirmPopup.Instance != null)
            ConfirmPopup.Instance.ShowNotice(AdministratorModeOffMessageId);
    }

    // 켜는 순간에만 먼저 묻는다(Figma "'On'을 클릭하면 바뀌기 전 '소녀 변신 금지 팝업'이 먼저 뜸").
    // 화면에 소녀가 없으면 바뀔 것이 없으므로 묻지 않는다(Figma "화면 내 변신한 소녀가 한명이라도 있을 때에만 뜨도록").
    // 판단은 매니저 값과의 차이로 한다 — RefreshControls가 저장값을 밀어넣거나, 취소로 토글을 되돌릴 때 다시 불려도
    // 매니저 값과 같으므로 팝업이 뜨지 않는다.
    public void OnGirlTransformBannedChanged(bool on)
    {
        if (_settings == null || on == _settings.GirlTransformBanned)
            return;
        bool turnsGirlsBack = CharacterManager.Instance != null && CharacterManager.Instance.HasGirlOnField();
        if (!on || !turnsGirlsBack || ConfirmPopup.Instance == null)
        {
            _settings.GirlTransformBanned = on;
            return;
        }

        ConfirmPopup.Instance.Show(
            GirlTransformBanMessageId,
            () => _settings.GirlTransformBanned = true,
            // SetIsOnWithoutNotify로 되돌리면 알약 그림이 켜진 채로 남는다. 알림이 와도 매니저 값과 같아 무시된다.
            () =>
            {
                if (_girlTransformBannedToggle != null)
                    _girlTransformBannedToggle.isOn = false;
            }
        );
    }

    public void OnParticleEffectsChanged(bool on)
    {
        if (_settings != null)
            _settings.ParticleEffects = on;
    }

    // ===== 일반 탭 아래 버튼. OnClick()에 인스펙터로 건다. [버그&피드백]은 데모에서 볼 수 없다는 안내만 띄운다. =====

    public void OnFeedbackClicked()
    {
        if (ConfirmPopup.Instance != null)
            ConfirmPopup.Instance.ShowNotice(DemoLockedMessageId);
    }

    public void OnCreditClicked()
    {
        if (CreditsPanel.Instance != null)
            CreditsPanel.Instance.Show();
    }

    public void OnQuitClicked()
    {
        if (ConfirmPopup.Instance == null)
            Quit();
        else
            ConfirmPopup.Instance.Show(QuitMessageId, Quit);
    }

    // 되돌릴 수 없는 일이라 팝업이 없으면 하지 않는다.
    public void OnResetGameClicked()
    {
        if (ConfirmPopup.Instance != null)
            ConfirmPopup.Instance.Show(ResetGameMessageId, GameProgressReset.ResetAll);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        // 에디터에서는 Application.Quit이 무시된다. 버튼이 동작하는지 볼 수 있게 Play를 멈춘다.
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 볼륨은 끄는 동안 소리에만 반영하고, 파일 저장은 손 뗄 때(OnVolumeReleased) 한다.
    public void OnMasterVolumeChanged(float value)
    {
        if (_settings != null)
            _settings.SetVolume(VolumeChannel.Master, value);
    }

    public void OnMusicVolumeChanged(float value)
    {
        if (_settings != null)
            _settings.SetVolume(VolumeChannel.Music, value);
    }

    public void OnSfxVolumeChanged(float value)
    {
        if (_settings != null)
            _settings.SetVolume(VolumeChannel.Sfx, value);
    }

    public void OnVolumeReleased()
    {
        if (_settings != null)
            _settings.CommitVolume();
    }

    public void OnMutedChanged(bool on)
    {
        if (_settings != null)
            _settings.Muted = on;
    }

    public void OnBgmTrackChanged(int index)
    {
        if (_settings != null && _bgmCatalog != null && index >= 0 && index < _bgmCatalog.Count)
            _settings.BgmTrackId = _bgmCatalog[index].id;
    }

    // ===== 매니저 → 컨트롤 =====

    /// <summary>
    /// 매니저의 현재 값을 컨트롤 전부에 밀어넣는다.
    /// 토글은 알림 없는 <c>SetIsOnWithoutNotify</c>를 쓰면 안 된다 — 알약 모양을 그리는 <see cref="SettingsPillToggle"/>이
    /// onValueChanged로만 다시 그려서, 값은 바뀌었는데 그림은 옛 상태로 남는다. 알림이 가는 <c>isOn</c> 대입을 쓴다.
    /// </summary>
    private void RefreshControls()
    {
        if (_alwaysOnTopToggle != null)
            _alwaysOnTopToggle.isOn = _settings.AlwaysOnTop;
        if (_languageDropdown != null)
            _languageDropdown.value = Array.IndexOf(LanguageCodes.All, _settings.Language);
        if (_spawnerCountVisibilityDropdown != null)
            _spawnerCountVisibilityDropdown.value = (int)_settings.SpawnerCountVisibility;
        if (_affinityVisibilityDropdown != null)
            _affinityVisibilityDropdown.value = (int)_settings.AffinityVisibility;
        if (_autoStartToggle != null)
            _autoStartToggle.isOn = _settings.AutoStart;
        if (_administratorModeToggle != null)
            _administratorModeToggle.isOn = _settings.AdministratorMode;
        if (_girlTransformBannedToggle != null)
            _girlTransformBannedToggle.isOn = _settings.GirlTransformBanned;
        if (_particleEffectsToggle != null)
            _particleEffectsToggle.isOn = _settings.ParticleEffects;
        RefreshReadyGlowRow();

        // 슬라이더 값 대입이 되돌려 보내는 SetVolume은 같은 값이라 무시된다(dirty가 생기지 않는다).
        if (_masterVolumeSlider != null)
            _masterVolumeSlider.value = _settings.GetVolume(VolumeChannel.Master);
        if (_musicVolumeSlider != null)
            _musicVolumeSlider.value = _settings.GetVolume(VolumeChannel.Music);
        if (_sfxVolumeSlider != null)
            _sfxVolumeSlider.value = _settings.GetVolume(VolumeChannel.Sfx);
        if (_mutedToggle != null)
            _mutedToggle.isOn = _settings.Muted;
        if (_bgmTrackDropdown != null && _bgmCatalog != null)
        {
            int index = _bgmCatalog.IndexOf(_settings.BgmTrackId);
            if (index >= 0 && index < _bgmTrackDropdown.options.Count)
                _bgmTrackDropdown.value = index;
        }
        RefreshBgmCaption();
    }

    // 소녀 변신을 금지하면 반짝일 일이 없으므로 그 줄을 고를 수 없게 흐린다(Figma). 고른 값은 그대로 남는다.
    private void RefreshReadyGlowRow()
    {
        if (_readyGlowDropdown == null)
            return;
        _readyGlowDropdown.value = Array.IndexOf(ReadyGlowOptionModes, _settings.ReadyGlowMode);
        bool usable = !_settings.GirlTransformBanned;
        _readyGlowDropdown.interactable = usable;
        _readyGlowDropdown.captionText.color = usable ? _readyGlowCaptionColor : DisabledCaptionText;
        if (_readyGlowRowLabel != null)
            _readyGlowRowLabel.color = usable ? _readyGlowLabelColor : DisabledRowText;
    }

    // 닫힌 드롭다운의 글자를 드롭다운에서 떼어 여기서만 쓴다. 드롭다운은 처음 켜질 때와 값이 바뀔 때 고른 항목 이름으로
    // 되돌려 놓아서, 그대로 두면 소리 탭을 처음 열 때 지금 나오는 곡이 지워진다.
    private void TakeOverBgmCaption()
    {
        if (_bgmTrackDropdown == null)
            return;
        _bgmCaption = _bgmTrackDropdown.captionText;
        _bgmTrackDropdown.captionText = null;
    }

    // 무작위를 골랐으면 닫힌 드롭다운에 지금 나오는 곡까지 보인다. 펼친 목록의 항목은 options의 글자라 그대로다.
    // 길어서 칸을 넘는 글자는 캡션에 붙은 MarqueeText가 흘린다.
    private void RefreshBgmCaption()
    {
        if (_settings == null || _bgmCatalog == null || _bgmCaption == null)
            return;
        var selected = _bgmCatalog.Resolve(_settings.BgmTrackId);
        if (selected == null)
            return;

        string caption = selected.displayName;
        if (selected.id == BgmCatalog.RandomId && _bgmPlayer != null && _bgmPlayer.NowPlaying != null)
            caption = string.Format(NowPlayingFormat, caption, _bgmPlayer.NowPlaying.displayName);
        // 같은 글자를 다시 넣지 않는다. 새 문자열이 들어가면 흐르던 글자가 처음으로 돌아간다.
        if (_bgmCaption.text != caption)
            _bgmCaption.text = caption;
    }

    // 탭 버튼의 OnClick()에 인스펙터로 거는 진입점. 인스펙터는 enum 인자를 넘길 수 없어 버튼별로 나눈다.
    // 그래픽 탭에서 다른 탭으로 갈 때는 저장하지 않은 변경이 있는지 먼저 묻는다(Figma 그래픽 미저장 팝업).
    public void ShowGeneralTab() => LeaveGraphicsThen(SettingsTab.General);

    public void ShowGraphicsTab() => SetTab(SettingsTab.Graphics);

    public void ShowSoundTab() => LeaveGraphicsThen(SettingsTab.Sound);

    private void LeaveGraphicsThen(SettingsTab tab)
    {
        if (_tab == SettingsTab.Graphics && _graphicsTab != null && !_graphicsTab.TryLeave(() => SetTab(tab)))
            return;
        SetTab(tab);
    }

    // 패널 닫기 질문. 그래픽 탭에 있을 때만 그래픽 컨트롤러에 묻는다. 팝업에서 확인하면 변경을 버린 뒤 다시 닫는다.
    private bool CanClosePanel()
    {
        if (_tab != SettingsTab.Graphics || _graphicsTab == null)
            return true;
        return _graphicsTab.TryLeave(() => UIManager.Instance?.Close(_panel));
    }

    // 닫히면 다음에 열 때 늘 일반 탭으로 보이게 한다(수정요청 시트). Closed는 CanClose(그래픽 미저장 질문)를
    // 통과한 뒤에만 울리므로 미저장 변경을 남긴 채 탭이 바뀌지 않는다. 뷰포트 편집 중 잠시 숨김은 닫힘이 아니라 탭이 그대로다.
    private void OnPanelClosed() => SetTab(SettingsTab.General);

    private void SetTab(SettingsTab tab)
    {
        _tab = tab;
        if (_generalRoot != null)
            _generalRoot.SetActive(tab == SettingsTab.General);
        if (_graphicsRoot != null)
            _graphicsRoot.SetActive(tab == SettingsTab.Graphics);
        if (_soundRoot != null)
            _soundRoot.SetActive(tab == SettingsTab.Sound);
        if (_graphicsFooter != null)
            _graphicsFooter.SetActive(tab == SettingsTab.Graphics);
        if (_generalTabOpening != null)
            _generalTabOpening.SetActive(tab == SettingsTab.General);
        if (_graphicsTabOpening != null)
            _graphicsTabOpening.SetActive(tab == SettingsTab.Graphics);
        if (_soundTabOpening != null)
            _soundTabOpening.SetActive(tab == SettingsTab.Sound);
        UpdateTabVisuals();
    }

    private void UpdateTabVisuals()
    {
        ApplyTabVisual(_generalTabImage, _tab == SettingsTab.General);
        ApplyTabVisual(_graphicsTabImage, _tab == SettingsTab.Graphics);
        ApplyTabVisual(_soundTabImage, _tab == SettingsTab.Sound);
    }

    // 탭을 바꿀 때만 불리므로 글자를 그때 찾는다(매 프레임이 아님).
    private void ApplyTabVisual(Image tab, bool active)
    {
        if (tab == null)
            return;
        tab.sprite = active ? _activeTabSprite : _inactiveTabSprite;
        var label = tab.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.color = active ? ActiveTabText : InactiveTabText;
    }
}
