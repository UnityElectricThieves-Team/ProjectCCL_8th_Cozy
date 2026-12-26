/// <summary>
/// 캐릭터의 단일 통합 상태. 게임 로직(<see cref="StateModule"/>)과 시각(<see cref="VisualModule"/>)이 같은 enum을 공유한다.
/// 명시적 Int 값은 BaseCharacterAnimatorController의 State 인덱스와 정합 — 함부로 재정렬 금지.
/// Animator에 실제로 넣는 값은 <see cref="VisualModule"/>의 AnimatorStateOf가 정한다(변신은 대기로 바꿔 넣는다).
/// 4와 8은 비워 둔다 — Animator에 옛 기상·착지 State가 그 번호로 남아 있어, 새 상태에 쓰면 엉뚱한 State가 재생된다.
/// 새 상태 추가 시: enum 값 추가 → BaseCharacterAnimatorController에 State + Any State 트랜지션 추가 → 종별 Override 슬롯에 클립 매핑.
/// </summary>
public enum CharacterState
{
    Idle = 0,
    Walk = 1,
    Run = 2,
    Sleep = 3,
    Pet = 5,
    Grabbed = 6,
    Fall = 7,
    Transform = 9,
    Interact = 10,
    IdleAction = 11,
}

/// <summary>캐릭터 폼. <see cref="UnityEngine.AnimatorOverrideController"/> 교체로 표현. Phase 8에서 본격 활용.</summary>
public enum CharacterForm
{
    Animal,
    Girl,
}
