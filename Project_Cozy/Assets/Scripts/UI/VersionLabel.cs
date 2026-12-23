using TMPro;
using UnityEngine;

/// <summary>
/// 게임 버전을 "V0.1.0"처럼 보여 준다. 버그 제보를 받을 때 어느 빌드인지 물어볼 수 있게 옵션 창에 둔다.
/// 값은 Player Settings의 Version(<see cref="Application.version"/>) 하나다. 버전을 올릴 때는 그곳만 바꾸고 글자는 고치지 않는다.
/// 숫자뿐이라 번역 키를 쓰지 않는다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class VersionLabel : MonoBehaviour
{
    private void Awake() => GetComponent<TMP_Text>().text = $"V{Application.version}";
}
