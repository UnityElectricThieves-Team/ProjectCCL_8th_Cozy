using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 상점 '장식' 슬롯 한 칸의 표시. 상품 아이콘·이름·가격을 채우고, 구매 버튼 클릭을 바깥(컨트롤러)으로 넘긴다.
/// 하트 차감과 소유 기록은 <see cref="ShopSystem"/>가 한 묶음으로 처리하고,
/// 이 슬롯은 구매 가능/불가능 시각과 보유 개수 표시만 책임진다.
/// 인스펙터 필드 구성은 <see cref="BackgroundItemSlot"/>과 동일하게 맞춰 두 슬롯을 일관되게 둔다.
/// 슬롯 프리팹 루트에 붙는다.
/// </summary>
public sealed class ShopItemSlot : MonoBehaviour
{
    [FormerlySerializedAs("_icon")]
    [SerializeField]
    private Image _preview;

    [SerializeField]
    private TMP_Text _nameText;

    [FormerlySerializedAs("_buyButton")]
    [SerializeField]
    private Button _button;

    [Tooltip("구매 버튼 배경 이미지. 살 수 있는지에 따라 스프라이트를 바꾼다.")]
    [SerializeField]
    private Image _buttonImage;

    [FormerlySerializedAs("_priceText")]
    [SerializeField]
    private TMP_Text _buttonLabel;

    [Tooltip("가격 옆 하트 아이콘. 장식은 항상 표시한다(참조만).")]
    [SerializeField]
    private GameObject _heartIcon;

    [Tooltip("살 수 있을 때 버튼 스프라이트.")]
    [SerializeField]
    private Sprite _buyableSprite;

    [Tooltip("잔액이 모자랄 때 버튼 스프라이트.")]
    [SerializeField]
    private Sprite _notBuyableSprite;

    // Figma 가격 글자: 연두(#EAFFDC). 살 수 없을 때는 같은 색 70%를 꺼진 버튼 바탕(#A8C47C)에 미리 섞은
    // 불투명 색이다 — 반투명은 빌드에서 바탕화면이 비친다.
    private static readonly Color AffordableColor = new Color32(0xEA, 0xFF, 0xDC, 0xFF);
    private static readonly Color UnaffordableColor = new Color32(0xD6, 0xED, 0xBF, 0xFF);

    private ShopItemDefinition _item;
    private Action<ShopItemDefinition> _onBuy;
    private LocalizationManager _localization;

    // 상품 이름이 언어를 따르므로, 언어가 바뀌면 이름(과 개수)을 다시 그린다.
    private void Awake()
    {
        _localization = LocalizationManager.Instance;
        if (_localization != null)
            _localization.LanguageChanged += RefreshOwned;
    }

    private void OnDestroy()
    {
        if (_localization != null)
            _localization.LanguageChanged -= RefreshOwned;
    }

    /// <summary>슬롯을 상품 하나로 채운다. 구매 버튼을 누르면 onBuy(item)을 부른다.</summary>
    public void Bind(ShopItemDefinition item, Action<ShopItemDefinition> onBuy)
    {
        _item = item;
        _onBuy = onBuy;

        RefreshOwned();
        if (_buttonLabel != null)
            _buttonLabel.text = item.CurrentPrice.ToString();
        if (_preview != null && item.icon != null)
            _preview.sprite = item.icon;

        if (_button != null)
        {
            _button.onClick.RemoveListener(HandleBuyClicked); // 재바인딩 시 중복 방지
            _button.onClick.AddListener(HandleBuyClicked);
        }
    }

    /// <summary>구매 가능 여부에 따라 가격 글씨색과 버튼 스프라이트(구매가능/불가)를 바꾼다.</summary>
    public void SetAffordable(bool affordable)
    {
        if (_buttonLabel != null)
            _buttonLabel.color = affordable ? AffordableColor : UnaffordableColor;
        if (_buttonImage != null && (_buyableSprite != null || _notBuyableSprite != null))
            _buttonImage.sprite = affordable ? _buyableSprite : _notBuyableSprite;
    }

    /// <summary>
    /// 보유 개수를 이름 옆에 붙여 다시 그린다(하나라도 있으면 "쿠션 x1"). 없으면 이름만.
    /// 1개부터 표시하는 이유는, 처음 산 순간에 화면이 그대로면 구매가 됐는지 알 수 없기 때문이다.
    /// 장식은 같은 걸 여러 개 살 수 있어서 "보유/미보유"가 아니라 개수를 보여준다.
    ///
    /// 개수를 위한 별도 라벨을 두지 않고 이름 텍스트를 재구성하는 이유는, 슬롯 프리팹에
    /// 새 오브젝트를 추가하지 않고 표시를 붙이기 위해서다. Figma에 개수 자리가 정해지면 그때 옮긴다.
    /// 이름 뒤에 개수를 이어 붙이지 않고 틀 문장(<c>UIShop.item_count</c>) 하나로 채운다 — 언어마다 어순이 다를 수 있다.
    /// 항상 번역 표의 이름에서 다시 만든다 — 현재 텍스트에 덧붙이면 갱신할 때마다 "x2 x3"로 쌓인다.
    /// </summary>
    public void RefreshOwned()
    {
        if (_nameText == null || _item == null)
            return;
        int count = ShopSystem.Instance != null ? ShopSystem.Instance.GetCount(_item.id) : 0;
        if (count > 0)
            // 글자 설정은 상품 이름의 것을 쓴다 — 사는 순간 이름의 크기나 자간이 달라지지 않게.
            LocalizationManager.SetTextStyledBy(
                _nameText,
                "UIShop.item_count",
                styleId: _item.NameKey,
                ("NAME", LocalizationManager.Localize(_item.NameKey)),
                ("ITEM_COUNT", count)
            );
        else
            LocalizationManager.SetText(_nameText, _item.NameKey);
    }

    /// <summary>이 슬롯이 표시 중인 상품 가격(컨트롤러가 구매 가능 여부 계산에 쓴다).</summary>
    public int Price => _item != null ? _item.CurrentPrice : 0;

    private void HandleBuyClicked() => _onBuy?.Invoke(_item);

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_nameText == null || _buttonLabel == null || _button == null)
            Debug.LogWarning($"[{nameof(ShopItemSlot)}] 슬롯 참조(_nameText/_buttonLabel/_button)가 비어 있음.", this);
    }
#endif
}
