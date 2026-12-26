/// <summary>
/// <see cref="SfxPlayer"/>가 낼 효과음의 종류. 값마다 SfxPlayer 인스펙터에 클립 칸이 하나씩 있다.
/// 직렬화하지 않는 enum이라(부르는 쪽 코드만 쓴다) 순서를 바꿔도 저장·프리팹 값이 깨지지 않는다.
/// 언제 어떤 소리를 내는지는 .claude/rules/unity/audio.md의 효과음 절에 있다.
/// </summary>
public enum SfxCue
{
    /// <summary>일반 버튼 클릭. 음원 UI_Button_Click.</summary>
    Click,

    /// <summary>구매·저장·적용 확정. 음원 UI_Button_Confirm_Soft.</summary>
    Confirm,

    /// <summary>캐릭터 쓰담(친밀도 클릭). 음원 Character_Affection_Click.</summary>
    Pet,

    /// <summary>소환할 수 있는 구름·변신할 수 있는 고양이에 커서를 올림. 음원 World_Ready_Hover.</summary>
    ReadyHover,

    /// <summary>해금된 캐릭터가 처음 나타남. 음원 Cloud_Girl_Appear.</summary>
    UnlockAppear,

    /// <summary>동물 → 소녀 변신 연출 시작. 음원 Character_Transform.</summary>
    HumanTransform,
}
