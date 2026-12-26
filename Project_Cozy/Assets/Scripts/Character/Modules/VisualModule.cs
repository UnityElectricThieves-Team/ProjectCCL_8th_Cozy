using System;
using UnityEngine;

/// <summary>
/// 캐릭터 시각의 단일 진입점. <see cref="UnityEngine.Animator"/>를 외부가 직접 만지지 못하게 막고
/// <c>Play</c> / <c>PlayOneShot</c> / <c>SetFacing</c> / <c>SetForm</c> API만 노출한다.
/// 순수 C# <see cref="SerializableAttribute"/> 클래스 — <see cref="BaseCharacterController"/>가 <c>[SerializeField]</c>로 nested 보유한다.
///
/// 소녀 폼의 그림은 늘 들고 있지 않는다. 캐릭터마다 수십 MB인데 대부분의 시간은 동물이라, 변신이 시작될 때
/// <c>Resources</c>에서 불러오고 동물로 돌아오면 놓는다. 프리팹이 소녀 클립 세트를 직접 참조하면 씬과 함께 늘 올라오므로 경로로만 든다.
/// 이유와 지킬 것은 .claude/rules/unity/character-girl-form.md.
/// OneShot은 float timer 기반(UniTask 미사용). 길이는 다음 Tick에 Animator state info에서 측정.
/// </summary>
[Serializable]
public sealed class VisualModule
{
    [Tooltip("베이스 Animator Controller의 Int 파라미터 이름.")]
    [SerializeField]
    private string _visualStateParameter = "VisualState";

    [Header("Form overrides")]
    [Tooltip("동물 폼 클립 세트. Phase 8에서 활용.")]
    [SerializeField]
    private AnimatorOverrideController _animalOverride;

    [Tooltip(
        "소녀 폼 클립 세트의 Resources 경로(예: GirlForms/Hera_Override). 변신할 때만 불러온다. "
            + "에셋을 직접 연결하면 소녀 그림이 늘 메모리에 올라오므로 경로로 적는다."
    )]
    [SerializeField]
    private string _girlOverridePath;

    [Tooltip("동물 폼 그림이 왼쪽을 보고 그려졌으면 켠다. 소녀 폼 그림은 늘 오른쪽을 본다고 본다.")]
    [SerializeField]
    private bool _animalArtFacesLeft = true;

    [Header("Startup")]
    [SerializeField]
    private CharacterForm _startForm = CharacterForm.Animal;

    [SerializeField]
    private CharacterState _startState = CharacterState.Idle;

    private BaseCharacterController _owner;
    private Animator _animator;
    private SpriteRenderer _spriteRenderer;
    private int _stateHash;

    // 소녀 클립 세트를 불러오는 요청. null이면 들고 있지 않다.
    private ResourceRequest _girlRequest;

    // 소녀 그림을 놓을 시각(Time.time). 음수면 놓을 예정이 없다.
    private float _girlReleaseAt = -1f;

    // 동물로 돌아온 뒤 소녀 그림을 놓기까지 기다리는 시간(초). 폼을 바꾼 프레임에는 렌더러가 아직 소녀 그림을 들고 있어,
    // 바로 놓으면 쓰는 중인 그림이라며 남는다.
    private const float GirlReleaseDelaySeconds = 1f;

    private bool _faceLeft;
    private bool _isBusy;
    private float _oneShotEndsAt;
    private bool _oneShotPendingLengthMeasure;

    public CharacterState CurrentState { get; private set; }
    public CharacterForm CurrentForm { get; private set; }
    public bool IsBusy => _isBusy;

    public event Action<CharacterState> StateChanged;

    public void Bind(BaseCharacterController owner)
    {
        _owner = owner;
        _animator = owner.Animator;
        _spriteRenderer = owner.SpriteRenderer;
        _stateHash = Animator.StringToHash(_visualStateParameter);
    }

    /// <summary>Start에서 한 번 호출 — 시작 폼·상태 적용.</summary>
    public void ApplyStartup()
    {
        ApplyForm(_startForm);
        ApplyState(_startState);
    }

    /// <summary>시각 상태 변경. <see cref="IsBusy"/>면 무시.</summary>
    public void Play(CharacterState state)
    {
        if (_isBusy)
            return;
        ApplyState(state);
    }

    /// <summary>OneShot 클립 재생. 길이는 다음 Tick에서 자동 측정. 이전 OneShot이 있으면 즉시 종료된다.</summary>
    public void PlayOneShot(CharacterState state)
    {
        _isBusy = false;
        ApplyState(state);
        _isBusy = true;
        _oneShotPendingLengthMeasure = true;
        _oneShotEndsAt = 0f;
    }

    /// <summary>이 폼의 그림을 불러오기 시작한다. 다 됐는지는 <see cref="IsFormReady"/>로 본다. 동물 폼은 늘 준비돼 있다.</summary>
    public void PrepareForm(CharacterForm form)
    {
        if (form != CharacterForm.Girl || _girlRequest != null)
            return;
        _girlRequest = Resources.LoadAsync<AnimatorOverrideController>(_girlOverridePath);
    }

    /// <summary>이 폼으로 멈춤 없이 바꿀 수 있는가. 불러오기에 실패했어도 true다 — 그때는 <see cref="SetForm"/>이 경고하고 건너뛴다.</summary>
    public bool IsFormReady(CharacterForm form) =>
        form != CharacterForm.Girl || (_girlRequest != null && _girlRequest.isDone);

    /// <summary>폼 즉시 교체. 현재 state는 유지되어 같은 state의 다른 폼 클립이 재생됨.</summary>
    public void SetForm(CharacterForm form)
    {
        ApplyForm(form);
    }

    /// <summary>캐릭터가 화면에서 바라볼 쪽을 정한다. 그림을 뒤집을지는 폼에 따라 <see cref="ApplyFacing"/>이 정한다.</summary>
    public void SetFacing(bool faceLeft)
    {
        _faceLeft = faceLeft;
        ApplyFacing();
    }

    /// <summary>좌우 반전. flipX 조작은 이 한 곳에 모은다. 두 폼의 원본 그림이 서로 반대쪽을 보므로,
    /// 바라볼 쪽이 그대로여도 폼이 바뀌면 다시 불러야 한다.</summary>
    private void ApplyFacing()
    {
        if (_spriteRenderer == null)
            return;
        bool artFacesLeft = CurrentForm == CharacterForm.Animal && _animalArtFacesLeft;
        _spriteRenderer.flipX = _faceLeft != artFacesLeft;
    }

    /// <summary>진행 중인 OneShot을 즉시 취소.</summary>
    public void CancelOneShot()
    {
        _isBusy = false;
        _oneShotPendingLengthMeasure = false;
    }

    public void Tick(float dt)
    {
        ReleaseUnusedGirlForm();

        if (!_isBusy)
            return;

        if (_oneShotPendingLengthMeasure)
        {
            if (_animator != null)
            {
                var len = _animator.GetCurrentAnimatorStateInfo(0).length;
                if (len > 0f)
                {
                    _oneShotEndsAt = Time.time + len;
                    _oneShotPendingLengthMeasure = false;
                    return;
                }
            }
            // length 측정 실패(Animator 미연결 또는 클립 길이 0) — 안전 폴백 1초
            _oneShotEndsAt = Time.time + 1f;
            _oneShotPendingLengthMeasure = false;
            return;
        }

        if (Time.time >= _oneShotEndsAt)
            _isBusy = false;
    }

    // 동물인데 소녀 그림을 들고 있으면 놓는다. 동물이 되는 길(Shift+우클릭, 시간 경과, 변신 금지, 변신 도중 취소)이 여럿이라
    // 길마다 부르지 않고 여기 한 곳에서 상태로 판단한다. 변신 중에는 곧 쓸 그림이라 놓지 않는다.
    private void ReleaseUnusedGirlForm()
    {
        if (_girlRequest == null)
            return;
        if (CurrentForm == CharacterForm.Girl || CurrentState == CharacterState.Transform || !_girlRequest.isDone)
        {
            _girlReleaseAt = -1f;
            return;
        }
        if (_girlReleaseAt < 0f)
        {
            _girlReleaseAt = Time.time + GirlReleaseDelaySeconds;
            return;
        }
        if (Time.time < _girlReleaseAt)
            return;

        _girlReleaseAt = -1f;
        _girlRequest = null;
        // 참조를 놓는 것만으로는 메모리에서 내려가지 않는다. 다른 캐릭터가 같은 그림을 쓰고 있으면 그것은 남는다.
        Resources.UnloadUnusedAssets();
    }

    // 미리 불러오지 않았으면(시작 폼이 소녀인 테스트 등) 여기서 끝날 때까지 기다린다. 요청의 asset을 읽으면 그 자리에서 마저 불러온다.
    private AnimatorOverrideController LoadGirlOverride()
    {
        PrepareForm(CharacterForm.Girl);
        return _girlRequest.asset as AnimatorOverrideController;
    }

    /// <summary>이 상태를 Animator의 어느 State로 그리는가. 대부분은 같은 이름이고, 변신만 대기로 그린다.
    /// 소녀 클립 세트에는 변신 그림이 없다. 빈 칸을 재생하면 Animator가 프리팹의 처음 그림(동물)으로 되돌려,
    /// 소녀 차례인데 고양이가 보인다. 전용 변신 그림이 생기면 여기를 함께 고친다.</summary>
    private static CharacterState AnimatorStateOf(CharacterState state) =>
        state == CharacterState.Transform ? CharacterState.Idle : state;

    private void ApplyState(CharacterState state)
    {
        CurrentState = state;
        if (_animator != null)
            _animator.SetInteger(_stateHash, (int)AnimatorStateOf(state));
        StateChanged?.Invoke(state);
    }

    private void ApplyForm(CharacterForm form)
    {
        if (_animator == null)
        {
            CurrentForm = form;
            return;
        }
        var ov = form == CharacterForm.Animal ? _animalOverride : LoadGirlOverride();
        if (ov == null)
        {
            // 오버라이드 미할당 — 폼 스왑을 건너뛴다. CurrentForm을 갱신하면 "내부 폼≠화면"
            // 불일치로 토글/게이트가 영구히 어긋나므로, 실패 시 폼도 그대로 둔다.
            Debug.LogWarning($"[VisualModule] '{form}' 폼 오버라이드가 비어 폼 스왑을 건너뜁니다.", _owner);
            return;
        }
        _animator.runtimeAnimatorController = ov;
        CurrentForm = form;
        ApplyFacing();
        // 같은 base를 공유하는 오버라이드 간 교체라 파라미터가 유지될 수도 있으나,
        // 혹시 리셋되는 경우를 대비해 현재 시각 상태를 새 컨트롤러에 다시 적용(보험).
        _animator.SetInteger(_stateHash, (int)AnimatorStateOf(CurrentState));
    }
}
