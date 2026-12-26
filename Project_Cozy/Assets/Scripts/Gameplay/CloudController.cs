using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 구름(스폰 포인트)의 중앙 컨트롤러 — <see cref="BaseCharacterController"/>에 대응하는 구름 버전.
///
/// - 누적 스폰 기운(<see cref="SpawnPointManager.CumulativeEnergy"/>)으로 해금할 수 있는 캐릭터가 남아 있으면 Activated,
///   아니면 Idle인 2상태 머신. 단 밖에서 <see cref="SetForcedIdle"/>로 묶으면 기운과 무관하게 Idle이다(튜토리얼).
///   상태가 바뀔 때만 그림 연출(<see cref="CloudVisual"/>)에 알린다 — Activated면 반짝인다.
///   둥둥·반짝임을 어떻게 그리는지는 CloudVisual이 맡고, 여기는 상태와 드래그 중인지만 넘긴다.
/// - 클릭(드래그가 아니었을 때) 시 다음 캐릭터 하나를 해금한다. 어떤 캐릭터가 얼마에 열리는지, 기록과 등장은
///   <see cref="CharacterOwnership"/>이 맡는다. 구름은 "지금 눌러도 되는가"와 "눌렸다"만 안다.
///   해금해도 기운은 차감하지 않는다.
/// - 프리팹을 직접 스폰하지 않는다. 기록을 거치지 않은 캐릭터는 재시작하면 사라지고, 1종류당 1개라는 제약도 깨진다
///   (.claude/rules/unity/character-ownership.md의 구름 항목).
/// - 밖으로는 "눌렀다 뗐다(끌기 아님)"(<see cref="ClickReleased"/>)와 "우클릭했다"(<see cref="RightClicked"/>)를 알린다.
///   구름은 누가 듣는지 모른다 — 튜토리얼이 구독해 센다.
///
/// 같은 GameObject에 <see cref="Collider2D"/>가 있어야 <see cref="InputInteractionManager"/>가 클릭을 라우팅한다.
/// 같은 GameObject에 <see cref="DraggableObject2D"/>가 있으면 드래그가 아니었을 때(mouse up 시점)에만 스폰한다.
///
/// 구름은 뷰포트 안에서만 산다. 확정 뷰포트(<see cref="ViewportScreenSettings.ViewportConfirmed"/>)를 받을 때마다
/// 그림이 온전히 들어가는 범위를 다시 구해, 드래그는 그 경계에서 멈추게 하고, 이미 밖에 있으면 안쪽 랜덤 위치로 옮긴다.
/// 기획이 "구름 스폰: 펑 연출 후 새 화면 안에 랜덤 재배치"로 정했다. 편집 중 프리뷰에는 따라가지 않고 [완료] 때 옮긴다(캐릭터와 같은 판단) —
/// 프리뷰마다 확정 신호를 울리면 끄는 동안 매 프레임 재배치된다. 배경·장식은 그림이라 프리뷰를 따로 듣는다.
/// </summary>
public sealed class CloudController : MonoBehaviour, IClickable, IRightClickable, IHoverable
{
    /// <summary>구름을 눌렀다 뗐을 때(끌기가 아니었을 때) 울린다. 해금 여부와 무관하다.</summary>
    public event System.Action ClickReleased;

    /// <summary>구름을 우클릭했을 때 울린다. 구름 자신은 우클릭에 아무것도 하지 않는다.</summary>
    public event System.Action RightClicked;

    private enum CloudState
    {
        Idle = 0,
        Activated = 1,
    }

    [Header("Refs")]
    [Tooltip("스폰 기운 소스(SpawnPointManager). 비우면 Awake에서 같은 GameObject에서 탐색.")]
    [SerializeField, FormerlySerializedAs("_counter")]
    private SpawnPointManager _spawnPoint;

    [Tooltip(
        "뷰포트 안에 넣을 그림(Visual 자식). 비우면 자식에서 처음 찾은 SpriteRenderer — 반짝임 덧그림이 아니라 Visual이 먼저 잡힌다."
    )]
    [SerializeField]
    private SpriteRenderer _renderer;

    [Tooltip("그림 연출(Visual 자식의 CloudVisual). 비우면 자식에서 탐색.")]
    [SerializeField]
    private CloudVisual _visual;

    private CloudState _current;
    private DraggableObject2D _draggable;
    private bool _unlockPending;
    private bool _forcedIdle;

    private ViewportScreenSettings _viewportSettings;
    private BaseSpaceCameraFitter _cameraFitter;
    private bool _placedOnce;

    private void Awake()
    {
        if (_spawnPoint == null)
            _spawnPoint = GetComponent<SpawnPointManager>();
        _draggable = GetComponent<DraggableObject2D>();
        if (_renderer == null)
            _renderer = GetComponentInChildren<SpriteRenderer>();
        if (_visual == null)
            _visual = GetComponentInChildren<CloudVisual>();
    }

    private void Start()
    {
        // 시작 상태를 명시적으로 적용 — 기운 0이면 Idle.
        ApplyState(IsReady() ? CloudState.Activated : CloudState.Idle);

        _viewportSettings = FindFirstObjectByType<ViewportScreenSettings>();
        _cameraFitter = FindFirstObjectByType<BaseSpaceCameraFitter>();
        if (_viewportSettings == null || _cameraFitter == null || _renderer == null)
        {
            Debug.LogWarning(
                $"[{nameof(CloudController)}] ViewportScreenSettings/BaseSpaceCameraFitter/SpriteRenderer 없음 — 구름이 뷰포트 밖에 놓일 수 있습니다.",
                this
            );
            return;
        }
        _viewportSettings.ViewportConfirmed += OnViewportConfirmed;

        // 첫 확정 신호가 이미 지나갔을 수 있다(viewport-coordinates.md의 "뷰포트가 처음 확정되기 전에는").
        if (_viewportSettings.IsReady)
            OnViewportConfirmed(_viewportSettings.Viewport);
    }

    private void OnDestroy()
    {
        if (_viewportSettings != null)
            _viewportSettings.ViewportConfirmed -= OnViewportConfirmed;
    }

    // ===== 뷰포트 안에 머물기 =====

    private void OnViewportConfirmed(RectInt viewportPx)
    {
        Rect area = _cameraFitter.BaseRectToWorld(viewportPx, _viewportSettings.BaseSpaceSize);
        Rect allowed = RootAreaKeepingSpriteInside(area);

        Vector3 p = transform.position;
        if (!allowed.Contains(p))
        {
            p.x = Random.Range(allowed.xMin, allowed.xMax);
            p.y = Random.Range(allowed.yMin, allowed.yMax);
            transform.position = p;
            // 켜면서 처음 자리를 잡는 것은 재배치가 아니라 연출을 내지 않는다.
            if (_placedOnce)
                WorldEffectPlayer.Play(WorldEffect.Poof, VisualCenter);
        }
        _placedOnce = true;

        if (_draggable != null)
            _draggable.SetBounds(allowed);
    }

    // 그림이 area 안에 온전히 들어가려면 루트(transform.position)가 어디까지 갈 수 있는가.
    // 루트와 그림 가장자리 사이 거리만큼 area를 안쪽으로 줄인다. 그림이 area보다 크면 가운데에 묶는다.
    // 그림은 둥둥 떠다니므로, 지금 위치가 아니라 쉬는 자리에서 위아래로 진폭만큼 넓힌 범위를 그림으로 본다.
    // 진폭을 Play 중에 바꾸면 다음 뷰포트 확정 때 반영된다.
    private Rect RootAreaKeepingSpriteInside(Rect area)
    {
        Bounds b = _renderer.bounds;
        Vector3 p = transform.position;

        float bobNow = _visual != null ? _visual.BobOffsetWorld : 0f;
        float bobAmp = _visual != null ? _visual.BobAmplitudeWorld : 0f;
        float spriteMinY = b.min.y - bobNow - bobAmp;
        float spriteMaxY = b.max.y - bobNow + bobAmp;

        float xMin = area.xMin + (p.x - b.min.x);
        float xMax = area.xMax - (b.max.x - p.x);
        float yMin = area.yMin + (p.y - spriteMinY);
        float yMax = area.yMax - (spriteMaxY - p.y);
        if (xMin > xMax)
            xMin = xMax = (xMin + xMax) * 0.5f;
        if (yMin > yMax)
            yMin = yMax = (yMin + yMax) * 0.5f;

        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    private void OnEnable()
    {
        if (_draggable != null)
            _draggable.PressEnded += OnPressEnded;
    }

    private void OnDisable()
    {
        if (_draggable != null)
            _draggable.PressEnded -= OnPressEnded;
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void Update()
    {
        // 잡고 끄는 동안은 둥둥을 멈춘다 — 그림이 커서 아래에서 흔들리지 않게. 놓으면 멈춘 자리에서 이어 간다.
        // CloudVisual과의 Update 순서는 정하지 않았다. 늦어도 1px 한 번이라 눈에 띄지 않는다.
        if (_visual != null)
            _visual.Paused = _draggable != null && _draggable.IsDragging;

        if (_spawnPoint == null)
            return;
        var desired = IsReady() ? CloudState.Activated : CloudState.Idle;
        if (desired != _current)
            ApplyState(desired);
    }

    // 해금 가능(=Activated) 여부. 눌러서 해금하면 다음 단계의 기운이 찰 때까지 Idle로 돌아간다. 묶여 있으면 늘 false.
    private bool IsReady() =>
        !_forcedIdle
        && _spawnPoint != null
        && CharacterOwnership.Instance != null
        && CharacterOwnership.Instance.HasUnlockable(_spawnPoint.CumulativeEnergy);

    /// <summary>
    /// 구름을 Idle로 묶거나 푼다. 묶여 있는 동안은 클릭 해금과 활성 반짝임이 멈추고, 둥둥·끌기·재배치는 그대로다.
    /// 튜토리얼이 건다 — 튜토리얼 클릭으로 쌓인 스폰 기운이 해금 기운에 닿아도 평소 해금이 일어나지 않게.
    /// </summary>
    public void SetForcedIdle(bool forced) => _forcedIdle = forced;

    /// <summary>보이는 구름 그림의 가운데(월드). 연출을 구름 위에 낼 때 쓴다.</summary>
    public Vector3 VisualCenter => _renderer != null ? _renderer.bounds.center : transform.position;

    /// <summary>현재 Activated(해금 가능) 상태인가. 디버그 표시 등 외부 노출용.</summary>
    public bool IsActivated => IsReady();

    // ===== 클릭 → 해금 =====

    public void OnClick()
    {
        // 드래그 컴포넌트가 있으면 드래그/클릭 구분이 끝나는 mouse up(OnPressEnded)에서 해금.
        if (_draggable != null)
        {
            _unlockPending = true;
            return;
        }
        ClickReleased?.Invoke();
        RequestUnlock();
    }

    private void OnPressEnded(bool wasDrag)
    {
        if (!_unlockPending)
            return;
        _unlockPending = false;
        if (wasDrag)
            return;
        ClickReleased?.Invoke();
        RequestUnlock();
    }

    public void OnRightClick() => RightClicked?.Invoke();

    // ===== 호버 → 소환 가능 알림 =====

    // 해금할 수 있을 때만 커서를 올리는 순간 호버음을 낸다. 튜토리얼에서 묶여 있으면 IsReady가 false라 울리지 않는다.
    // 픽셀 검사 없이 콜라이더(그림 외곽선)만 본다 — 판정 모양이 이미 그림이라 충분하다(interaction-hit.md).
    public void OnHoverEnter()
    {
        if (IsReady())
            SfxPlayer.Play(SfxCue.ReadyHover);
    }

    public void OnHoverExit() { }

    /// <summary>해금할 수 있는 캐릭터가 있으면 하나를 해금한다. 없으면(Idle) 아무 일도 하지 않는다.
    /// 묶여 있으면(<see cref="SetForcedIdle"/>) 해금하지 않는다 — 상태 계산만 막으면 클릭이 상태를 보지 않고 해금한다.
    /// 해금된 캐릭터는 CharacterOwnership이 뷰포트 안 랜덤 위치에서 떨어뜨린다.</summary>
    private void RequestUnlock()
    {
        if (_forcedIdle || _spawnPoint == null || CharacterOwnership.Instance == null)
            return;
        CharacterOwnership.Instance.TryUnlockNext(_spawnPoint.CumulativeEnergy);
    }

    private void ApplyState(CloudState next)
    {
        _current = next;
        if (_visual != null)
            _visual.SetActivated(next == CloudState.Activated);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (GetComponent<Collider2D>() == null)
            Debug.LogWarning($"[{nameof(CloudController)}] '{name}' needs a Collider2D for clicks to register.", this);
        // 칸을 먼저 본다 — 프리팹 임포트 중에는 자식 탐색이 비어 나와 경고가 거짓으로 뜬다.
        if (_visual == null && GetComponentInChildren<CloudVisual>(true) == null)
            Debug.LogWarning(
                $"[{nameof(CloudController)}] '{name}' has no CloudVisual — the cloud won't bob or shine.",
                this
            );
    }
#endif
}
