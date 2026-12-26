using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 같은 오브젝트의 버튼이 눌리면 클릭음을 낸다. 버튼에 붙이기만 하면 되고 설정할 것은 없다.
///
/// onClick에 코드로 거는 것은 ui-panels.md "버튼 OnClick은 인스펙터에서 배선한다"의 예외다.
/// 이유와 이 컴포넌트를 달지 않는 버튼의 기준은 .claude/rules/unity/audio.md의 효과음 절에 있다.
/// </summary>
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public sealed class ButtonClickSfx : MonoBehaviour
{
    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(PlayClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(PlayClick);
    }

    private static void PlayClick() => SfxPlayer.Play(SfxCue.Click);
}
