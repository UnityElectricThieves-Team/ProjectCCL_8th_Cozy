using UnityEngine;

/// <summary>
/// 캐릭터 단일 개체의 메인 컴포넌트. 라이프사이클을 받아 4개 module(<see cref="StateModule"/>/<see cref="VisualModule"/>/<see cref="AffinityModule"/>/<see cref="ScaleModule"/>)에 위임한다.
/// non-sealed — 종별 자식 클래스(Cat/Dog 등)가 상속한다. 이번 마일스톤(Phase 1~7)은 base만, 자식 클래스 도입은 Phase 10.
///
/// IStateOwner 구현 — State 클래스가 호출하는 정책 수치·거동 API를 노출. 정책 수치는 StateModule에 위임,
/// 지면 높이·거주 영역·중력·좌표 갱신은 본체가 담당. 접지를 언제 강제할지는 StateModule이 정한다(EnforceFloor).
/// </summary>
public class BaseCharacterController : MonoBehaviour, IStateOwner
{
    [Header("Unity refs")]
    [SerializeField]
    private Animator _animator;

    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    [Tooltip("[미사용] 읽는 코드가 없다. 발 위치 계산에 쓰였으나 이제 루트가 곧 발이라 필요 없다. 제거 대기.")]
    [SerializeField]
    private Collider2D _visualCollider;

    [Tooltip(
        "좌클릭 입력 어댑터(자식 Visual에 부착). 비우면 Awake에서 자식에서 찾는다.\n"
            + "잡기 오프셋을 '누른 순간'의 커서로 재기 위해 참조한다."
    )]
    [SerializeField]
    private HoldClickEvent _holdInput;

    [Tooltip(
        "알파 호버 판정(자식 Visual에 부착). 비우면 Awake에서 자식에서 찾는다.\n"
            + "좌클릭이 이 캐릭터를 향한 것인지 가리는 데 쓴다."
    )]
    [SerializeField]
    private OpaqueHoverable _hoverGate;

    [Header("Gravity")]
    [Tooltip("아래 가속도. FallState가 매 프레임 -gravity*dt로 적용.")]
    [SerializeField]
    private float _gravity = 1.296f;

    [Header("Walk boundary")]
    [SerializeField, Min(0f)]
    [Tooltip(
        "동물일 때 발에서 몸 옆면까지의 가로 거리(루트 배율 1 기준, 월드 단위). 거주 영역의 좌우 끝에서 이만큼 안쪽에 멈춘다."
    )]
    private float _animalHalfWidth = 0.9f;

    [SerializeField, Min(0f)]
    [Tooltip(
        "소녀일 때 발에서 몸 옆면까지의 가로 거리(루트 배율 1 기준, 월드 단위). Idle 클립의 외곽선을 재서 넣는다."
    )]
    private float _girlHalfWidth = 1.4f;

    [Header("Modules")]
    [SerializeField]
    private StateModule _state = new StateModule();

    [SerializeField]
    private VisualModule _visual = new VisualModule();

    [SerializeField]
    private AffinityModule _affinity = new AffinityModule();

    [SerializeField]
    private ScaleModule _scale = new ScaleModule();

    // 이 캐릭터가 머무를 수 있는 월드 영역. 밖에서 SetLivingArea로 주입한다(기본은 제한 없음).
    // 캐릭터는 이 사각형이 무엇에서 왔는지 모른다 — 뷰포트를 아는 것은 Gameplay/Viewport 쪽이다.
    private Rect _livingArea;
    private bool _hasLivingArea;

    // 소녀 변신 금지 여부. 밖에서 SetGirlTransformBanned로 주입한다(기본은 허용).
    // 거주 영역과 같은 방식이다 — 캐릭터는 이 값이 유저 설정에서 왔다는 것을 모른다.
    private bool _girlTransformBanned;

    // 변신 가능 반짝임을 언제 보일지. 밖에서 SetReadyGlowMode로 주입한다.
    private ReadyGlowMode _readyGlowMode = ReadyGlowMode.UntilTransformed;

    // ReadyGlowMode.ForTenSeconds가 반짝이는 시간(초). 설정 화면의 선택지 문구가 "10초간"이라 문구와 함께 바꾼다.
    private const float LimitedGlowSeconds = 10f;

    // 변신할 수 있게 된 뒤 흐른 시간(초). 변신하거나 금지되어 조건이 풀리면 0으로 돌아간다.
    private float _readySeconds;

    /// <summary>소녀가 된 직후 울린다. 도감 알림처럼 "처음 소녀가 된 순간"을 기록하는 쪽이 듣는다.</summary>
    public event System.Action BecameGirl;

    // 잡기(꾹 누르기) 막기. 밖에서 SetGrabBlocked로 주입한다(기본은 허용). 튜토리얼이 쓰담 장면 동안 건다 —
    // 쓰담하다 잡히면 낙하가 되어 우클릭 변신이 거부되기 때문이다. 쓰담은 막지 않는다.
    private bool _grabBlocked;

    // 소녀가 된 시각(Time.time). 소녀일 때만 의미가 있다.
    // 폼은 저장하지 않으므로 재시작하면 언제나 동물로 시작한다 — 기획의 "2시간 전에 껐다 켜도 동물로 복귀"가 이것으로 성립한다.
    private float _girlSince;

    // Start가 한 번 돌았는가. 숨었다 다시 켜질 때(도감 소환)의 OnEnable과, 처음 켜질 때의 OnEnable을 가른다.
    private bool _started;

    // 다시 켜진 뒤 첫 Update에서 그림 상태를 다시 넣어야 하는가. 이유는 OnEnable 주석.
    private bool _resyncVisual;

    /// <summary>거주 영역이 아직 안 들어온 씬에서 쓰는 지면 높이. 인스펙터로 열지 않는다 —
    /// 조절 가능한 바닥이 있으면 그게 다른 오차(발 위치 어긋남 등)의 보정값 노릇을 하다가,
    /// 지면 정의가 바뀌는 순간 보정이 통째로 사라진다. 실제로 그렇게 어긋난 전례가 있다.</summary>
    private const float FallbackFloorY = 0f;

    /// <summary>실제로 서고 걷는 바닥 높이(월드 y).
    /// 거주 영역이 주어졌으면 **그 아래 변이 곧 지면**이다 — 뷰포트를 올리든 내리든 지면이 따라간다
    /// (기획 §2.1.1: "땅바닥은 항상 뷰포트 하단 변에 포함되며 뷰포트와 함께 이동한다").
    ///
    /// private으로 둔다. 높이를 밖에 내주면 "발이 바닥에 있는가"를 호출자마다 다시 쓰게 되고,
    /// 비교 방식이 갈라진다. 판정이 필요하면 <see cref="IsFootOnGround"/>를 쓴다.</summary>
    private float FloorY => _hasLivingArea ? _livingArea.yMin : FallbackFloorY;

    public Animator Animator => _animator;
    public SpriteRenderer SpriteRenderer => _spriteRenderer;
    public Collider2D VisualCollider => _visualCollider;

    /// <summary>눈에 보이는 몸의 가운데(월드). 그림 칸은 투명 여백이 한쪽에 몰려 있어 <c>bounds.center</c>가 몸에서 벗어난다.
    /// 그래서 그림 메시의 범위에서 구한다. 메시를 읽을 때 배열을 만들므로 매 프레임 부르지 않는다.</summary>
    public Vector3 VisualCenter
    {
        get
        {
            Sprite sprite = _spriteRenderer.sprite;
            if (sprite == null)
                return transform.position;

            Vector2[] vertices = sprite.vertices;
            Vector2 min = vertices[0];
            Vector2 max = vertices[0];
            foreach (Vector2 v in vertices)
            {
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }
            Vector2 center = SpriteFlip.Apply((min + max) * 0.5f, _spriteRenderer.flipX, _spriteRenderer.flipY);
            return _spriteRenderer.transform.TransformPoint(center);
        }
    }

    public StateModule State => _state;
    public VisualModule Visual => _visual;
    public AffinityModule Affinity => _affinity;
    public ScaleModule Scale => _scale;

    // ===== IStateOwner: 정책 수치 (StateModule에 위임) =====
    public float WalkSpeed => _state.WalkSpeed;
    public float RunSpeed => _state.RunSpeed;
    public float WalkMinDistance => _state.WalkMinDistance;
    public float Gravity => _gravity;
    public float TransformDuration => _state.TransformDuration;
    public float IdleActionDuration => _state.IdleActionDuration;
    public float PetDuration => _state.PetDuration;

    public float NextIdleDuration() => _state.NextIdleDuration();

    public bool RollIdleAction() => _state.RollIdleAction();

    // ===== IStateOwner: 위치 =====
    // **루트가 곧 발이다.** 프리팹에서 Visual 자식을 올려 스프라이트 아래 끝을 루트 원점에 맞춰 둔다.
    // 그래서 transform.position을 그냥 읽는 코드도 자동으로 발을 가리킨다 — 발 위치를 코드 필드로
    // 들고 있으면 그 필드를 부르는 코드만 옳아지고 나머지는 조용히 틀린다.
    // 왜 이 규약인지는 .claude/rules/unity/character-ground.md.
    public Vector2 WorldPosition => transform.position;

    // ===== IStateOwner: 상태 전환 =====
    public void ChangeState(CharacterState nextId) => _state.ChangeState(nextId);

    protected virtual void Awake()
    {
        if (_animator == null)
            _animator = GetComponent<Animator>();
        if (_spriteRenderer == null)
            _spriteRenderer = GetComponent<SpriteRenderer>();
        if (_visualCollider == null && _spriteRenderer != null)
            _visualCollider = _spriteRenderer.GetComponent<Collider2D>();
        if (_holdInput == null)
            _holdInput = GetComponentInChildren<HoldClickEvent>();
        if (_hoverGate == null)
            _hoverGate = GetComponentInChildren<OpaqueHoverable>();

        _state.Bind(this);
        _visual.Bind(this);
        _affinity.Bind(this);
        _scale.Bind(this);

        RegisterExtraStates(_state);

        _state.StateChanged += OnStateChanged;
    }

    protected virtual void Start()
    {
        _visual.ApplyStartup();
        _state.StartUp();
        _started = true;
    }

    protected virtual void OnEnable()
    {
        _state.Subscribe();
        _scale.Subscribe();
        if (_hoverGate != null)
            _hoverGate.OpaqueHoverEntered += OnOpaqueHoverEntered;

        // 숨었다 다시 켜지는 것은 도감 소환뿐이고, 소환은 언제나 위에서 떨어진다. 그래서 같은 상태여도 낙하로 다시 들어간다.
        // "지면 위면 낙하, 아니면 대기"로 고르지 않는 이유: 그 판정은 아직 숨기 전의 거주 영역(옛 지면)으로 하게 된다.
        // 상태는 여기서 바로 바꾼다 — 곧이어 등록될 때 접지 강제가 돌아도 낙하는 세로를 스스로 쥐어 바닥으로 끌려가지 않는다.
        // 그림은 다음 Update로 미룬다 — Animator는 자식에 있어 루트의 OnEnable보다 늦게 켜지고, 그 사이 넣은 값은 지워질 수 있다.
        // 처음 켜질 때는 Start(StartUp)가 시작 상태를 고른다.
        if (_started)
        {
            _resyncVisual = true; // 먼저 켠다 — 아래 상태 전환이 아직 안 켜진 Animator에 값을 넣지 않게(OnStateChanged)
            _state.ForceEnter(CharacterState.Fall);
        }
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    protected virtual void Update()
    {
        if (_resyncVisual)
        {
            _resyncVisual = false;
            _visual.CancelOneShot();
            _visual.Play(_state.CurrentStateId);
        }

        var dt = Time.deltaTime;
        _state.Tick(dt);
        _visual.Tick(dt);
        _affinity.TickAwake(dt, _state.CurrentStateId == CharacterState.Sleep);
        _readySeconds = IsReadyForGirl ? _readySeconds + dt : 0f;

        // 소녀 유지 시간이 지나면 동물로 돌아간다(시간은 GameBalance). 요청이 거부되면(수면·낙하 등) 다음 프레임에
        // 다시 요청한다. 받아들여지면 변신 중 잠금으로 조용해지고, 폼이 동물로 바뀌는 순간 이 조건이 꺼진다.
        if (_visual.CurrentForm == CharacterForm.Girl && Time.time - _girlSince >= GameBalance.GirlFormSeconds)
            RequestRevertToAnimal();
    }

    protected virtual void OnDisable()
    {
        _state.Unsubscribe();
        if (_hoverGate != null)
            _hoverGate.OpaqueHoverEntered -= OnOpaqueHoverEntered;
    }

    // 지금 우클릭하면 변신이 받아들여질 때만 알린다. 판정은 커서를 올리는 순간 한 번만 한다.
    private void OnOpaqueHoverEntered()
    {
        if (CanRequestTransform)
            SfxPlayer.Play(SfxCue.ReadyHover);
    }

    protected virtual void OnDestroy()
    {
        _state.StateChanged -= OnStateChanged;
    }

    // ===== Hook (자식 클래스 확장점) =====

    protected virtual void RegisterExtraStates(StateModule state) { }

    private void OnStateChanged(CharacterState state)
    {
        // 변신음은 동물 → 소녀일 때만. 폼은 변신 중간에 바뀌고 이 이벤트는 진입 직후라, 지금 폼이 동물이면 소녀가 되는 쪽이다.
        // 아래 이른 반환보다 앞에 둔다 — 그림을 미루는 것과 소리는 관계가 없다.
        if (state == CharacterState.Transform && _visual.CurrentForm == CharacterForm.Animal)
            SfxPlayer.Play(SfxCue.HumanTransform);

        // 다시 켜진 직후에는 그림을 다음 Update에서 한꺼번에 맞춘다(OnEnable 주석).
        if (_resyncVisual)
            return;
        _visual.Play(state);
    }

    // ===== UnityEvent에서 호출 가능한 공개 메서드 =====

    /// <summary>캐릭터를 좌클릭한 순간: 친밀도 누적 + 쓰담 진입.
    /// <c>HoldClickEvent</c>의 On Press Start에서 호출한다.
    ///
    /// 호버가 아니라 클릭인 것이 핵심이다 — 마우스를 올려두기만 해서는 아무 일도 일어나지 않는다.
    /// 쓰담은 모션이 끝나면 스스로 Idle로 돌아가므로 짝이 되는 "종료" 메서드가 없다.</summary>
    public void OnPetInput()
    {
        _affinity.AddOnPet();
        // 친밀도가 상한에 닿아도 낸다 — 클릭에 대한 반응이라, 조용해지면 고장처럼 보인다(audio.md).
        SfxPlayer.Play(SfxCue.Pet);
        RequestPet();
    }

    // ===== External triggers — StateModule에 위임 =====
    public void RequestSleep() => _state.RequestSleep();

    public void RequestWakeUp() => _state.RequestWakeUp();

    public void RequestFall() => _state.RequestFall();

    public void RequestPet() => _state.RequestPet();

    public void RequestGrab()
    {
        if (_grabBlocked)
            return;
        _state.RequestGrab();
    }

    /// <summary>동물 → 소녀 변신 요청. 친밀도가 변신 임계 이상일 때만 받는다(AILogic.md §Transform).
    /// 이미 소녀면 무시한다 — 기획은 우클릭을 동물 → 소녀, Shift+우클릭을 소녀 → 동물로 나눴다.
    /// CharacterInteractionRelay.OnRightClick에서 호출.</summary>
    public void RequestTransform()
    {
        if (!CanRequestTransform)
            return;
        _state.RequestTransform();
    }

    /// <summary>지금 우클릭하면 동물 → 소녀 변신이 받아들여지는가. 변신 가능 호버음도 이 판정을 쓴다 —
    /// 조건을 한 곳에 모아 두어 소리와 실제 변신이 어긋나지 않게 한다.</summary>
    public bool CanRequestTransform =>
        // 금지 중에는 변신 시스템 자체를 끈다(UserSettings.md). 소녀는 금지를 거는 순간 동물로 돌아가 있다.
        !_girlTransformBanned
        && _visual.CurrentForm == CharacterForm.Animal
        && _affinity.CanHumanTransform
        && _state.CanEnterTransform;

    // 변신 조건을 채운 동물인가. 자는 중·낙하 중처럼 지금 잠깐 변신할 수 없는 상태는 따지지 않는다 —
    // 반짝임이 그때마다 꺼졌다 켜지면 산만하다.
    private bool IsReadyForGirl =>
        !_girlTransformBanned
        && _visual.CurrentForm == CharacterForm.Animal
        && _affinity.CanHumanTransform
        && _state.CurrentStateId != CharacterState.Transform;

    /// <summary>지금 변신 가능 반짝임을 보일 것인가. 그리는 쪽(<see cref="ReadyGlow"/>)이 매 프레임 묻는다.</summary>
    public bool ShowsReadyGlow =>
        IsReadyForGirl
        && _readyGlowMode switch
        {
            ReadyGlowMode.UntilTransformed => true,
            ReadyGlowMode.OnHover => IsPointerOnSelf,
            ReadyGlowMode.ForTenSeconds => _readySeconds < LimitedGlowSeconds,
            _ => false,
        };

    /// <summary>소녀 → 동물 변신 요청. 조건 없이 받는다(잠금·공중·수면 중이면 StateModule이 거부한다).
    /// 이미 동물이면 무시한다. CharacterInteractionRelay.OnShiftRightClick에서 호출.</summary>
    public void RequestRevertToAnimal()
    {
        if (_visual.CurrentForm != CharacterForm.Girl)
            return;
        _state.RequestTransform();
    }

    // ===== IStateOwner: 물리/표현 헬퍼 =====

    /// <summary>수평 이동. 거주 영역에 막혀 요청한 만큼 못 갔으면 false를 돌려준다
    /// (WalkState가 이걸 보고 제자리걸음 대신 반대로 돌아선다).</summary>
    public bool MoveHorizontal(float deltaX)
    {
        Vector3 p = transform.position;

        float desiredX = p.x + deltaX;
        float allowedX = ClampToWalkRange(desiredX);

        p.x = allowedX;
        transform.position = p;

        return Mathf.Approximately(allowedX, desiredX);
    }

    public void ApplyVerticalDelta(float deltaY)
    {
        var p = transform.position;
        p.y += deltaY;
        transform.position = p;
    }

    public void SetWorldPosition(Vector2 worldPos)
    {
        if (_hasLivingArea)
        {
            // 가로는 MoveHorizontal과 같은 경계를 쓴다. 세로는 발 한 점 기준이다(character-ground.md).
            worldPos.x = ClampToWalkRange(worldPos.x);
            worldPos.y = Mathf.Clamp(worldPos.y, _livingArea.yMin, _livingArea.yMax);
        }
        transform.position = new Vector3(worldPos.x, worldPos.y, transform.position.z);
    }

    /// <summary>
    /// 이 캐릭터가 머무를 수 있는 월드 영역을 지정한다. 걷기도 드래그도 이 밖으로 나가지 못하고,
    /// **이 영역의 아래 변이 곧 지면**이다.
    ///
    /// 캐릭터는 이 사각형이 무엇에서 왔는지 모른다 — 월드 좌표로 환산된 결과만 받는다.
    /// 뷰포트에서 환산해 걸어주는 것은 <c>Gameplay/Viewport/ViewportLivingAreaBinder</c>다.
    ///
    /// 발이 지금 밖에 있으면 영역 안의 랜덤한 가로 위치 지면으로 옮긴다(뷰포트를 캐릭터 밑에서 줄인 경우).
    /// 기획이 "펑 연출 후 새 화면 안에 랜덤 재배치"로 정했다. 파괴·재생성이 아니라 위치만 옮기므로 친밀도 등 상태는 그대로다.
    /// </summary>
    public void SetLivingArea(Rect worldArea)
    {
        _livingArea = worldArea;
        _hasLivingArea = true;
        bool relocated = false;

        Vector3 p = transform.position;
        if (p.x < _livingArea.xMin || p.x > _livingArea.xMax)
        {
            TryGetWalkRange(out float minX, out float maxX);
            p.x = Random.Range(minX, maxX);
            p.y = _livingArea.yMin;
            transform.position = p;
            relocated = true;
        }
        else
        {
            KeepBodyInLivingArea();
        }

        // 세로는 접지 규칙이 정한다 — 공중에 있는 캐릭터를 바닥으로 끌어내리면 안 되고, 그 판정은 상태가 안다.
        // 다음 Update까지 미루지 않고 여기서 부른다. 미루면 뷰포트가 바뀐 그 프레임 동안
        // 발이 지면에서 떨어진 채로 렌더된다.
        _state.EnforceFloor();

        if (relocated)
            WorldEffectPlayer.Play(WorldEffect.Poof, VisualCenter);
    }

    /// <summary>걸어갈 목적지를 뽑을 가로 범위. 거주 영역이 아직 안 들어왔으면 false.
    ///
    /// 거주 영역 <see cref="Rect"/>를 통째로 내주지 않는다 — 그 아래 변이 곧 지면 높이인데,
    /// 높이를 밖에 내주면 "발이 바닥에 있는가"를 호출자마다 다시 쓰게 되고 비교 방식이 갈라진다
    /// (<see cref="IsFootOnGround"/> 참고). 가로만 내주면 그 규약을 건드리지 않는다.</summary>
    public bool TryGetWalkRange(out float minX, out float maxX)
    {
        if (!_hasLivingArea)
        {
            minX = 0f;
            maxX = 0f;
            return false;
        }

        // 몸이 영역 밖으로 나가지 않게 반너비만큼 안쪽으로 좁힌다. 영역이 몸보다 좁으면 가운데 한 점이 된다.
        float halfWidth = _visual.CurrentForm == CharacterForm.Girl ? _girlHalfWidth : _animalHalfWidth;
        halfWidth = Mathf.Min(halfWidth * transform.localScale.x, _livingArea.width * 0.5f);
        minX = _livingArea.xMin + halfWidth;
        maxX = _livingArea.xMax - halfWidth;
        return true;
    }

    private float ClampToWalkRange(float x) =>
        TryGetWalkRange(out float minX, out float maxX) ? Mathf.Clamp(x, minX, maxX) : x;

    // 제자리에서 몸 너비가 달라졌을 때(변신, 크기 설정) 영역 끝에 걸친 몸을 안으로 들인다.
    private void KeepBodyInLivingArea()
    {
        Vector3 p = transform.position;
        float x = ClampToWalkRange(p.x);
        if (Mathf.Approximately(x, p.x))
            return;
        p.x = x;
        transform.position = p;
    }

    /// <summary>지금 커서가 이 캐릭터의 불투명 픽셀 위에 있는가.
    /// 좌클릭이 캐릭터를 향한 것인지 가릴 때 쓴다 — 자는 캐릭터를 눌렀을 때 기상 대신 쓰담이
    /// 뜨게 하려면 이 구분이 있어야 한다.
    ///
    /// **알려진 한계** — 커서가 캐릭터에 막 닿은 그 프레임에 누르면 호버 판정이 아직 서지 않아
    /// false가 나오고, 그 클릭은 캐릭터 밖 입력으로 취급되어 캐릭터를 깨운다. 커서가 도착하는
    /// 프레임과 클릭이 정확히 겹쳐야 하는 조건이라 손으로 재현하기 어렵다.</summary>
    public bool IsPointerOnSelf => _hoverGate != null && _hoverGate.IsOpaqueHovered;

    /// <summary>지금 누르고 있는 좌클릭이 시작된 순간의 커서 월드 좌표. 누르는 중이 아니면 false.
    /// 잡기 오프셋의 기준점이다 — 자세한 이유는 <c>HoldClickEvent.TryGetPressWorld</c>.</summary>
    public bool TryGetPressAnchor(out Vector2 world)
    {
        if (_holdInput != null)
            return _holdInput.TryGetPressWorld(out world);

        world = Vector2.zero;
        return false;
    }

    public void SetFacing(float direction)
    {
        _visual.SetFacing(direction < 0f);
    }

    public CharacterForm CurrentForm => _visual.CurrentForm;

    public void PrepareForm(CharacterForm form) => _visual.PrepareForm(form);

    public bool IsFormReady(CharacterForm form) => _visual.IsFormReady(form);

    public void SetForm(CharacterForm form)
    {
        // 동물→소녀 변신 도중에 금지가 걸리면, 이펙트 중간의 폼 스왑이 소녀를 되살린다. 여기서 막는다.
        if (form == CharacterForm.Girl && _girlTransformBanned)
            return;
        _visual.SetForm(form);
        KeepBodyInLivingArea();
        // 폼 스왑이 실제로 일어났을 때만 잰다 — 애니메이터 오버라이드가 비어 있으면 VisualModule이 스왑을 건너뛴다.
        if (form == CharacterForm.Girl && _visual.CurrentForm == CharacterForm.Girl)
        {
            _girlSince = Time.time;
            BecameGirl?.Invoke();
        }
        if (form == CharacterForm.Animal && _visual.CurrentForm == CharacterForm.Animal)
            _affinity.RestartTransformCount();
    }

    /// <summary>
    /// 소녀 변신을 금지하거나 푼다. 금지하는 순간 소녀인 캐릭터는 이펙트 없이 즉시 동물로 돌아간다 —
    /// 정상 변신 요청으로 되돌리면 수면·낙하·들림 중에는 요청이 거부되어 소녀가 남는다.
    /// 유저 설정에서 값을 읽어 걸어주는 것은 <see cref="CharacterManager"/>다.
    /// </summary>
    public void SetGirlTransformBanned(bool banned)
    {
        _girlTransformBanned = banned;
        if (banned && _visual.CurrentForm == CharacterForm.Girl)
        {
            _visual.SetForm(CharacterForm.Animal);
            _affinity.RestartTransformCount();
        }
    }

    /// <summary>변신 가능 반짝임을 언제 보일지 정한다. 유저 설정에서 값을 읽어 걸어주는 것은 <see cref="CharacterManager"/>다.
    /// 값이 바뀌면 시간을 처음부터 센다 — 이미 변신할 수 있는 캐릭터에서도 방금 고른 "10초간"이 바로 보인다.</summary>
    public void SetReadyGlowMode(ReadyGlowMode mode)
    {
        // 다른 설정을 바꿔도 불리므로, 값이 그대로면 세던 시간을 건드리지 않는다.
        if (_readyGlowMode == mode)
            return;
        _readyGlowMode = mode;
        _readySeconds = 0f;
    }

    /// <summary>잡기(꾹 누르기)를 막거나 푼다. 쓰담은 그대로 받는다. 튜토리얼이 건다.</summary>
    public void SetGrabBlocked(bool blocked) => _grabBlocked = blocked;

    /// <summary>튜토리얼 전용. 변신 조건을 채워 다음 우클릭에 바로 변신할 수 있게 한다. 누적 친밀도는 바뀌지 않는다.</summary>
    public void MarkHumanTransformReady() => _affinity.MarkHumanTransformReady();

    /// <summary>
    /// 유저 설정의 캐릭터 크기 배율을 건다. 루트 스케일이라 발(루트)은 제자리에 남는다.
    /// 유저 설정에서 값을 읽어 걸어주는 것은 <see cref="CharacterManager"/>다.
    /// </summary>
    public void SetUserScale(float multiplier)
    {
        _scale.UserMultiplier = multiplier;
        KeepBodyInLivingArea();
    }

    // ===== IStateOwner: Ground =====

    /// <summary>발이 지면에 닿았거나 그 아래로 파묻혔으면 true.
    /// 허용 오차가 없다 — 접지를 "추적하는 상태"가 아니라 매 프레임 강제되는 결과로 다루므로,
    /// 낙하가 지면을 지나친 프레임에 정확히 걸리는 것으로 충분하다.</summary>
    public bool IsFootOnGround() => transform.position.y <= FloorY;

    public void SnapToFloor()
    {
        var p = transform.position;
        float floor = FloorY;
        // 이미 붙어 있으면 transform을 건드리지 않는다. 정확성 장치가 아니라 매 프레임 쓰기를 아끼는
        // 최적화다 — 아래 대입이 정확한 값을 쓰므로 다음 프레임에는 반드시 걸린다.
        if (Mathf.Approximately(p.y, floor))
            return;
        p.y = floor;
        transform.position = p;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        var foot = WorldPosition;
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(foot, 0.03f);
        // 바닥선(y=FloorY)과 발→바닥 거리 표시.
        float floor = FloorY;
        Gizmos.color = Color.green;
        Gizmos.DrawLine(new Vector3(foot.x - 1f, floor, 0f), new Vector3(foot.x + 1f, floor, 0f));
        Gizmos.DrawLine(new Vector3(foot.x, foot.y, 0f), new Vector3(foot.x, floor, 0f));

        // 거주 영역(있으면) — 캐릭터가 나갈 수 없는 경계.
        if (!_hasLivingArea)
            return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(_livingArea.center, new Vector3(_livingArea.width, _livingArea.height, 0f));
    }
#endif
}
