using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상점 '배경' 탭의 카드 한 칸. 넓은 미리보기 + 이름 + 상태에 따라 바뀌는 버튼 하나를 보여준다.
/// 버튼은 Figma 기획대로 3상태다:
/// - 미보유 → "구매"(가격+하트, 살 수 있으면 활성 스프라이트/없으면 불가 스프라이트)
/// - 보유·미사용 → "사용"
/// - 보유·사용중 → "사용 취소"(노란 버튼)
///
/// 실제 상태는 <see cref="BackgroundSystem"/>가 들고, 이 슬롯은 표시와 클릭 전달만 한다.
/// 상태가 바뀌면(구매/사용/잔액 변화) 이벤트를 받아 <see cref="RefreshState"/>로 다시 그린다.
/// 배경 슬롯 프리팹 루트에 붙는다.
/// </summary>
public sealed class BackgroundItemSlot : MonoBehaviour
{
    [SerializeField]
    private Image _preview;

    [SerializeField]
    private TMP_Text _nameText;

    [SerializeField]
    private Button _button;

    [SerializeField]
    private Image _buttonImage;

    [SerializeField]
    private TMP_Text _buttonLabel;

    [Tooltip("구매 상태에서만 보이는 하트 아이콘(사용/사용취소 때는 숨김).")]
    [SerializeField]
    private GameObject _heartIcon;

    [Tooltip("살 수 있을 때 버튼 배경 스프라이트.")]
    [SerializeField]
    private Sprite _buyableSprite;

    [Tooltip("잔액이 모자랄 때 버튼 배경 스프라이트.")]
    [SerializeField]
    private Sprite _notBuyableSprite;

    [Tooltip("사용 중일 때([사용 취소]) 버튼 배경 스프라이트.")]
    [SerializeField]
    private Sprite _inUseSprite;

    // Figma 버튼 글자: 연두(#EAFFDC). 살 수 없을 때와 [사용 취소]는 같은 색 70%인데, 반투명은 빌드에서
    // 바탕화면이 비치므로 각 버튼 바탕(꺼진 초록 #A8C47C, 노랑 #D1913F)에 미리 섞은 불투명 색을 쓴다.
    private static readonly Color AffordableColor = new Color32(0xEA, 0xFF, 0xDC, 0xFF);
    private static readonly Color UnaffordableColor = new Color32(0xD6, 0xED, 0xBF, 0xFF);
    private static readonly Color InUseColor = new Color32(0xE3, 0xDE, 0xAD, 0xFF);

    private ShopItemDefinition _item;
    private LocalizationManager _localization;

    // 가격일 때 글자 칸은 하트 왼쪽에 오른쪽 정렬로 놓인다(프리팹 값). 하트가 없는 "사용"/"사용 취소"는
    // Figma에서 버튼 가운데에 있으므로, 그때만 글자 칸을 버튼 폭 전체로 펴고 가운데 정렬로 바꾼다.
    private Vector2 _priceLabelPosition;
    private Vector2 _priceLabelSize;
    private TextAlignmentOptions _priceLabelAlignment;

    // 상품 이름과 버튼 글자("사용"/"사용 취소")가 언어를 따르므로, 언어가 바뀌면 다시 그린다.
    private void Awake()
    {
        if (_buttonLabel != null)
        {
            var rt = _buttonLabel.rectTransform;
            _priceLabelPosition = rt.anchoredPosition;
            _priceLabelSize = rt.sizeDelta;
            _priceLabelAlignment = _buttonLabel.alignment;
        }

        _localization = LocalizationManager.Instance;
        if (_localization != null)
            _localization.LanguageChanged += OnLanguageChanged;
    }

    private void OnDestroy()
    {
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        RefreshName();
        RefreshState();
    }

    /// <summary>슬롯을 배경 상품 하나로 채운다.</summary>
    public void Bind(ShopItemDefinition item)
    {
        _item = item;
        RefreshName();
        if (_preview != null && item.icon != null)
            _preview.sprite = item.icon;

        if (_button != null)
        {
            _button.onClick.RemoveListener(OnButtonClicked); // 재바인딩 시 중복 방지
            _button.onClick.AddListener(OnButtonClicked);
        }
        RefreshState();
    }

    /// <summary>보유·사용·잔액 상태에 맞춰 버튼 라벨/스프라이트/하트 표시를 갱신한다.</summary>
    public void RefreshState()
    {
        if (_item == null)
            return;
        var bg = BackgroundSystem.Instance;
        int hearts = HeartSystem.Instance != null ? HeartSystem.Instance.CurrentHearts : 0;

        bool owned = bg != null && bg.IsOwned(_item.id);
        bool active = bg != null && bg.IsActive(_item.id);

        if (!owned)
        {
            bool affordable = hearts >= _item.price;
            SetLabel(_item.price.ToString(), affordable ? AffordableColor : UnaffordableColor);
            PlaceLabel(besideHeart: true);
            if (_heartIcon != null)
                _heartIcon.SetActive(true);
            if (_buttonImage != null && (_buyableSprite != null || _notBuyableSprite != null))
                _buttonImage.sprite = affordable ? _buyableSprite : _notBuyableSprite;
        }
        else
        {
            SetLabel(
                LocalizationManager.Localize(active ? "UIShop.button.unuse" : "UIShop.button.use"),
                active ? InUseColor : AffordableColor
            );
            PlaceLabel(besideHeart: false);
            if (_heartIcon != null)
                _heartIcon.SetActive(false);
            var sprite = active ? _inUseSprite : _buyableSprite;
            if (_buttonImage != null && sprite != null)
                _buttonImage.sprite = sprite;
        }
    }

    private void RefreshName()
    {
        if (_nameText != null && _item != null)
            LocalizationManager.SetText(_nameText, _item.NameKey);
    }

    private void PlaceLabel(bool besideHeart)
    {
        if (_buttonLabel == null || _buttonImage == null)
            return;
        var rt = _buttonLabel.rectTransform;
        if (besideHeart)
        {
            rt.anchoredPosition = _priceLabelPosition;
            rt.sizeDelta = _priceLabelSize;
            _buttonLabel.alignment = _priceLabelAlignment;
        }
        else
        {
            rt.anchoredPosition = new Vector2(0f, _priceLabelPosition.y);
            rt.sizeDelta = new Vector2(_buttonImage.rectTransform.rect.width, _priceLabelSize.y);
            _buttonLabel.alignment = TextAlignmentOptions.Center;
        }
    }

    private void SetLabel(string text, Color color)
    {
        if (_buttonLabel == null)
            return;
        // 같은 라벨이 가격과 "사용" 문구를 오가므로, 가격일 때도 언어 폰트에 맞춰 둔다.
        LocalizationManager.ApplyFont(_buttonLabel);
        _buttonLabel.text = text;
        _buttonLabel.color = color;
    }

    // 현재 상태를 읽어 알맞은 동작 하나를 수행한다. 결과(구매/사용/해제)는 이벤트로 슬롯들에 되돌아온다.
    // 소리도 여기서 고른다 — 구매 성공·사용은 확정음, 해제·구매 실패는 클릭음(audio.md). 그래서 이 버튼에는 ButtonClickSfx를 달지 않는다.
    private void OnButtonClicked()
    {
        var bg = BackgroundSystem.Instance;
        if (bg == null || _item == null)
            return;

        if (!bg.IsOwned(_item.id))
        {
            SfxPlayer.Play(bg.TryBuy(_item) ? SfxCue.Confirm : SfxCue.Click);
        }
        else if (!bg.IsActive(_item.id))
        {
            bg.Use(_item.id);
            SfxPlayer.Play(SfxCue.Confirm);
        }
        else
        {
            bg.CancelUse(_item.id);
            SfxPlayer.Play(SfxCue.Click);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_preview == null || _nameText == null || _button == null || _buttonLabel == null)
            Debug.LogWarning(
                $"[{nameof(BackgroundItemSlot)}] 참조(_preview/_nameText/_button/_buttonLabel)가 비어 있음.",
                this
            );
    }
#endif
}
