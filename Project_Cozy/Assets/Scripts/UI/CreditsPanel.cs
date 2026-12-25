using TMPro;
using UnityEngine;

/// <summary>
/// 만든 사람을 보여 주는 크레딧 창. 설정 창의 [크레딧] 버튼이 연다.
/// 씬에 하나만 두고 <see cref="Instance"/>로 찾는다 — 설정 패널 프리팹은 씬 오브젝트를 참조할 수 없어서다.
/// 역할 이름은 번역 키로 채우고, 사람 이름·제품 이름은 고유명사라 프리팹에 글자 그대로 둔다.
/// </summary>
[RequireComponent(typeof(UIPanel))]
[DisallowMultipleComponent]
public sealed class CreditsPanel : MonoBehaviour
{
    public static CreditsPanel Instance { get; private set; }

    [
        SerializeField,
        Tooltip("게임 이름을 채울 글자. 이름은 버전 표시와 같은 곳(Player Settings의 Product Name)에서 가져온다.")
    ]
    private TMP_Text _gameTitle;

    private UIPanel _panel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        _panel = GetComponent<UIPanel>();
        if (_gameTitle != null)
            _gameTitle.text = Application.productName;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void Show() => UIManager.Instance?.Open(_panel);
}
