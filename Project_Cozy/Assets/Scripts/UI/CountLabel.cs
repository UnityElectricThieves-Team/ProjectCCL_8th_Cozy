using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 구름·캐릭터 위에 뜨는 수치. 구름은 누적 스폰 기운, 캐릭터는 누적 친밀도를 숫자로 보여 준다.
/// 보일지는 설정 일반 탭의 '구름 수치'·'캐릭터 수치'가 정한다(Figma '구름/캐릭터 수치 표시' 프레임).
/// - 항상 표시
/// - 자동 숨기기: 구름·캐릭터의 그림 상자 안에 커서가 있을 때만 표시
/// - 표시 안함
///
/// 대상의 프리팹 안, 수치를 띄울 자리에 놓은 TMP 글자에 붙인다. 대상은 부모 계층에서 찾는다.
/// 숫자는 언어와 무관해 번역하지 않고, 폰트도 바꾸지 않는다(LocalizationManager를 거치지 않는다).
/// 글자 색은 프리팹에서 순백이 아닌 중간 회색으로 둔다. 흰 바탕(브라우저 등) 위에서 흰 글자가 사라졌기 때문이다(2026-11-14 피드백).
/// 순수 검정은 클릭 통과 구멍으로 처리되므로 쓰지 않는다.
/// 캐릭터가 소녀일 때는 글자 앵커(부모)를 정해 둔 만큼 더 올린다. 소녀 그림이 커서 동물 높이에 두면 숫자가 소녀를 가린다.
///
/// 값은 이벤트가 아니라 매 프레임 정수 비교로 따라간다. 스폰 기운에는 변경 이벤트가 없고, 친밀도는 복원이 이벤트를 울리지
/// 않기 때문이다(.claude/rules/unity/character-affinity.md). 글자는 값이 바뀔 때만 다시 만든다.
/// </summary>
public sealed class CountLabel : MonoBehaviour
{
    private enum Source
    {
        SpawnEnergy,
        Affinity,
    }

    [Tooltip("무엇을 표시할지. 구름은 SpawnEnergy, 캐릭터는 Affinity.")]
    [SerializeField]
    private Source _source;

    [SerializeField]
    private TMP_Text _label;

    [Tooltip(
        "캐릭터가 소녀일 때 글자 앵커(부모)를 프리팹 높이보다 더 올리는 양(캐릭터 로컬 단위). 소녀 그림이 동물보다 커서 "
            + "같은 높이면 숫자가 소녀를 가린다. 구름(SpawnEnergy)에서는 쓰지 않는다."
    )]
    [SerializeField]
    private float _girlExtraHeight = 2.5f;

    private SpawnPointManager _spawnPoint;
    private BaseCharacterController _character;
    private SpriteRenderer _box; // 자동 숨기기의 호버 판정 상자
    private SettingsManager _settings;
    private WindowsCursorToUnityScreen _cursorSource;
    private Camera _camera;

    private CountVisibility _visibility = CountVisibility.AutoHide;
    private int _shownValue = -1;

    // 캐릭터 글자는 앵커(부모)째로 옮긴다 — 글자 자신의 위치는 0으로 두는 규약(character-ground.md).
    private Transform _anchor;
    private Vector3 _anchorBasePosition;
    private CharacterForm _appliedForm = CharacterForm.Animal;

    /// <summary>켜 있는 동안 모든 수치를 숨긴다. 튜토리얼이 자기 카운터와 숫자가 겹쳐 보이지 않게 건다.
    /// 설정값은 건드리지 않고, 매 프레임 보이기 판정에서 함께 본다.</summary>
    public static bool Suppressed { get; set; }

    // 도메인 리로드 없이 Play에 들어가므로 정적 값은 Play 시작마다 비운다(WorldInputLock과 같은 이유).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Suppressed = false;

    private void Awake()
    {
        if (_label == null)
            _label = GetComponent<TMP_Text>();
        if (_source == Source.SpawnEnergy)
        {
            _spawnPoint = GetComponentInParent<SpawnPointManager>();
            _box = _spawnPoint != null ? _spawnPoint.GetComponentInChildren<SpriteRenderer>() : null;
        }
        else
        {
            _character = GetComponentInParent<BaseCharacterController>();
            _box = _character != null ? _character.GetComponentInChildren<SpriteRenderer>() : null;
            if (_character != null && transform.parent != _character.transform)
            {
                _anchor = transform.parent;
                _anchorBasePosition = _anchor.localPosition;
            }
        }
    }

    private void Start()
    {
        if (_label == null || (_spawnPoint == null && _character == null))
        {
            Debug.LogError($"[{nameof(CountLabel)}] TMP_Text 또는 대상({_source})을 찾지 못했습니다.", this);
            enabled = false;
            return;
        }

        _camera = Camera.main;
        _cursorSource = FindFirstObjectByType<WindowsCursorToUnityScreen>();
        _settings = SettingsManager.Instance;
        if (_settings != null)
            _settings.Changed += OnSettingsChanged;
        OnSettingsChanged();
    }

    private void OnDestroy()
    {
        if (_settings != null)
            _settings.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged()
    {
        if (_settings != null)
            _visibility =
                _source == Source.SpawnEnergy ? _settings.SpawnerCountVisibility : _settings.AffinityVisibility;
        if (_visibility == CountVisibility.Hidden)
            _label.enabled = false;
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void Update()
    {
        if (_visibility == CountVisibility.Hidden)
            return;

        bool show = !Suppressed && (_visibility == CountVisibility.Always || IsCursorOverBox());
        _label.enabled = show;
        if (!show)
            return;

        FollowForm();

        int value =
            _source == Source.SpawnEnergy ? _spawnPoint.CumulativeEnergy : _character.Affinity.CumulativeAffinity;
        if (value == _shownValue)
            return;
        _shownValue = value;
        // TMP의 SetText(서식, float)는 할당이 없지만 1677만을 넘으면 float이라 끝자리가 틀린다(스폰 기운은 10억까지 간다).
        // 값이 바뀔 때만 오는 자리라 문자열 할당을 감수한다.
        _label.text = value.ToString();
    }

    // 소녀 그림은 동물보다 커서, 같은 높이에 두면 숫자가 소녀를 가린다. 폼이 바뀔 때만 앵커를 옮긴다.
    // 폼에는 변경 이벤트가 없어 매 프레임 enum 하나를 비교한다(값을 따라가는 방식과 같다).
    private void FollowForm()
    {
        if (_anchor == null)
            return;
        CharacterForm form = _character.CurrentForm;
        if (form == _appliedForm)
            return;
        _appliedForm = form;
        Vector3 p = _anchorBasePosition;
        if (form == CharacterForm.Girl)
            p.y += _girlExtraHeight;
        _anchor.localPosition = p;
    }

    // Figma "구름/캐릭터 박스 안에 마우스 포인터 호버되었을 때만". 픽셀이 아니라 그림 상자로 본다.
    private bool IsCursorOverBox()
    {
        if (_box == null || _camera == null)
            return false;
        // 빌드의 클릭 통과 중에는 Mouse.current가 멈추므로 OS 커서 기반 좌표를 먼저 쓴다(다른 호버 판정과 같은 방식).
        Vector2 screen;
        if (_cursorSource != null)
            screen = _cursorSource.UnityScreenPosition;
        else if (Mouse.current != null)
            screen = Mouse.current.position.ReadValue();
        else
            return false;
        Vector3 world = _camera.ScreenToWorldPoint(screen);
        Bounds b = _box.bounds;
        return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
    }
}
