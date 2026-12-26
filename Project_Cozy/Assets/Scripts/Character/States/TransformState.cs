using UnityEngine;

/// <summary>
/// 변신(동물 ↔ 소녀) 상태. 기획서 §🛡️ "상태 잠금"의 중단 불가 액션이라, <see cref="StateModule.IsLockedState"/>에
/// 이미 포함되어 진행 중 외부 Request*가 무시된다(모션 캔슬 방지).
/// <see cref="IStateOwner.TransformDuration"/> 동안 머물며 중간 지점에서 폼을 스왑한 뒤 Idle로 복귀한다.
/// 변신 전용 그림이 없어 그동안 지금 폼의 대기 동작이 보인다(<see cref="VisualModule"/>의 AnimatorStateOf).
/// 소녀 그림은 들어오는 순간 불러오기 시작한다. 중간 지점까지 다 못 불러왔으면 이 상태에 머물며 기다렸다가 스왑하고,
/// 스왑한 뒤 남은 절반을 마저 보여 준다.
/// </summary>
public sealed class TransformState : BaseCharacterState
{
    public override CharacterState Id => CharacterState.Transform;
    public override string Name => "Transform";

    private float _endsAt;
    private float _swapAt;
    private bool _swapped;
    private float _halfDuration;
    private CharacterForm _nextForm;

    public override void OnEnter(IStateOwner owner)
    {
        var dur = owner.TransformDuration;
        _endsAt = Time.time + dur;
        _halfDuration = dur * 0.5f;
        _swapAt = Time.time + _halfDuration; // 중간 지점에 폼 스왑
        _swapped = false;
        _nextForm = owner.CurrentForm == CharacterForm.Animal ? CharacterForm.Girl : CharacterForm.Animal;
        owner.PrepareForm(_nextForm);
    }

    public override void Tick(IStateOwner owner, float dt)
    {
        if (!_swapped && Time.time >= _swapAt && owner.IsFormReady(_nextForm))
        {
            owner.SetForm(_nextForm);
            _swapped = true;
            _endsAt = Time.time + _halfDuration;
        }

        if (_swapped && Time.time >= _endsAt)
            owner.ChangeState(CharacterState.Idle);
    }
}
