using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 상점 패널 내용물(Content)의 두뇌. '장식'과 '배경' 두 모드를 하나가 관리한다 —
/// 선택된 탭에 따라 진열 상품·행 프리팹·열 수·버튼 동작이 달라진다.
/// 탭을 누르면 <see cref="SetMode"/>가 기존 행을 비우고 그 모드로 다시 채운다.
///
/// - 장식: <see cref="ShopItemRow"/>에 <see cref="ShopItemSlot"/>을 3개씩. 버튼=설치 모드 진입, 자리를 확정할 때 하트 차감.
/// - 배경: <see cref="BackgroundItemRow"/>에 <see cref="BackgroundItemSlot"/>을 2개씩. 버튼=구매→사용→사용취소(<see cref="BackgroundSystem"/>).
///
/// 패널 루트에 붙는다. 패널은 CanvasGroup으로 숨기므로(SetActive 아님) 이 컴포넌트는 계속 살아 있다.
/// 구독은 <see cref="OnEnable"/>/<see cref="OnDisable"/>에서 걸고 푼다.
/// </summary>
public sealed class ShopPanelContentController : MonoBehaviour
{
    private enum ShopMode
    {
        Decoration,
        Background,
    }

    [Tooltip("행을 만들어 넣을 부모. 두 모드가 공유한다.")]
    [SerializeField]
    private Transform _content;

    [Header("장식 탭")]
    [FormerlySerializedAs("_rowPrefab")]
    [SerializeField]
    private ShopItemRow _decorationRowPrefab;

    [FormerlySerializedAs("_slotPrefab")]
    [SerializeField]
    private ShopItemSlot _decorationSlotPrefab;

    [Header("배경 탭")]
    [SerializeField]
    private BackgroundItemRow _backgroundRowPrefab;

    [SerializeField]
    private BackgroundItemSlot _backgroundSlotPrefab;

    // 상품 목록은 두 탭 다 여기 두지 않는다 — ShopSystem과 BackgroundSystem이 각자 카탈로그를 들고,
    // 이 화면은 받아서 자기 규칙으로 정렬해 그린다.

    [Header("탭 버튼")]
    [SerializeField]
    private Button _decorationTab;

    [SerializeField]
    private Button _backgroundTab;

    [Tooltip("활성/비활성 그림을 바꿔 낄 탭 배경 이미지. 탭 글자는 이 이미지의 자식에서 찾는다.")]
    [SerializeField]
    private Image _decorationTabImage;

    [SerializeField]
    private Image _backgroundTabImage;

    [Tooltip("켜진 탭 그림과 꺼진 탭 그림(꺼짐은 Figma의 반투명을 패널 바탕에 미리 섞어 불투명하게 받은 것).")]
    [SerializeField]
    private Sprite _activeTabSprite;

    [SerializeField]
    private Sprite _inactiveTabSprite;

    // Figma 탭 글자색: 켜짐 흰색, 꺼짐은 흰색 70% 투명.
    // 반투명은 빌드에서 바탕화면이 비치므로, 꺼진 탭 그림(#AE9A6A)에 미리 섞은 불투명 색(#E7E1D2)을 쓴다.
    private static readonly Color ActiveTabText = Color.white;
    private static readonly Color InactiveTabText = new Color32(0xE7, 0xE1, 0xD2, 0xFF);

    private readonly List<ShopItemRow> _decorationRows = new();
    private readonly List<BackgroundItemRow> _backgroundRows = new();

    // 진열 순서로 정렬한 상품 목록. 행을 다시 만들 때마다 채워 쓰는 재사용 버퍼다.
    // 탭은 한 번에 하나만 열리고 ClearRows가 매번 싹 지우고 다시 만들기 때문에, 두 탭이 이 하나를 번갈아 써도 된다.
    private readonly List<ShopItemDefinition> _sortedItems = new();
    private ShopMode _mode = ShopMode.Decoration;

    private void Awake()
    {
        if (_decorationTab != null)
            _decorationTab.onClick.AddListener(() => SetMode(ShopMode.Decoration));
        if (_backgroundTab != null)
            _backgroundTab.onClick.AddListener(() => SetMode(ShopMode.Background));
    }

    private void OnEnable()
    {
        var hearts = HeartSystem.Instance;
        if (hearts != null)
            hearts.HeartsChanged += OnHeartsChanged;

        var bg = BackgroundSystem.Instance;
        if (bg != null)
        {
            bg.OwnedChanged += OnBackgroundStateChanged;
            bg.ActiveBackgroundChanged += OnActiveBackgroundChanged;
        }

        // 장식 보유 개수 갱신. HeartsChanged로는 부족하다 — TryBuyAndPlace가 하트를 먼저 차감하므로
        // 그쪽 갱신은 개수가 올라가기 전에 돌아 옛 개수를 그린다.
        var shop = ShopSystem.Instance;
        if (shop != null)
            shop.OwnedChanged += OnShopOwnedChanged;

        SetMode(_mode); // 현재 모드로 (재)구성 + 상태 반영
    }

    private void OnDisable()
    {
        var hearts = HeartSystem.Instance;
        if (hearts != null)
            hearts.HeartsChanged -= OnHeartsChanged;

        var bg = BackgroundSystem.Instance;
        if (bg != null)
        {
            bg.OwnedChanged -= OnBackgroundStateChanged;
            bg.ActiveBackgroundChanged -= OnActiveBackgroundChanged;
        }

        var shop = ShopSystem.Instance;
        if (shop != null)
            shop.OwnedChanged -= OnShopOwnedChanged;
    }

    private void SetMode(ShopMode mode)
    {
        _mode = mode;
        ClearRows();
        if (mode == ShopMode.Decoration)
            BuildDecorationRows();
        else
            BuildBackgroundRows();
        UpdateTabVisuals();
        Refresh();
    }

    private void ClearRows()
    {
        _decorationRows.Clear();
        _backgroundRows.Clear();
        if (_content == null)
            return;
        for (int i = _content.childCount - 1; i >= 0; i--)
        {
            var child = _content.GetChild(i).gameObject;
            child.SetActive(false); // 이번 프레임 레이아웃에서 즉시 빠지도록
            Destroy(child);
        }
    }

    private void BuildDecorationRows()
    {
        if (_content == null || _decorationRowPrefab == null || _decorationSlotPrefab == null)
            return;

        var system = ShopSystem.Instance;
        if (system == null)
        {
            Debug.LogWarning(
                $"[{nameof(ShopPanelContentController)}] 씬에 {nameof(ShopSystem)}이 없어 장식 탭을 채울 수 없음.",
                this
            );
            return;
        }

        BuildSortedItems(system.AvailableDecorations);
        if (_sortedItems.Count == 0)
        {
            Debug.LogWarning(
                $"[{nameof(ShopPanelContentController)}] {nameof(ShopSystem)}의 장식 목록이 비어 있음.",
                system
            );
            return;
        }

        int i = 0;
        while (i < _sortedItems.Count)
        {
            var row = Instantiate(_decorationRowPrefab, _content);
            _decorationRows.Add(row);
            i += row.Populate(_sortedItems, i, _decorationSlotPrefab, TryPurchase);
        }
    }

    private void BuildBackgroundRows()
    {
        if (_content == null || _backgroundRowPrefab == null || _backgroundSlotPrefab == null)
            return;

        // 목록을 못 구하면 배경 탭이 조용히 텅 빈 채로 열린다. 원인을 찾기 어려우므로 시끄럽게 알린다.
        var system = BackgroundSystem.Instance;
        if (system == null)
        {
            Debug.LogWarning(
                $"[{nameof(ShopPanelContentController)}] 씬에 {nameof(BackgroundSystem)}이 없어 배경 탭을 채울 수 없음.",
                this
            );
            return;
        }

        BuildSortedItems(system.AvailableBackgrounds);
        if (_sortedItems.Count == 0)
        {
            Debug.LogWarning(
                $"[{nameof(ShopPanelContentController)}] {nameof(BackgroundSystem)}의 배경 목록이 비어 있음.",
                system
            );
            return;
        }

        int i = 0;
        while (i < _sortedItems.Count)
        {
            var row = Instantiate(_backgroundRowPrefab, _content);
            _backgroundRows.Add(row);
            i += row.Populate(_sortedItems, i, _backgroundSlotPrefab);
        }
    }

    /// <summary>
    /// 카탈로그를 진열 순서로 정렬해 <see cref="_sortedItems"/>에 담는다. 두 탭이 함께 쓴다.
    /// 시스템이 준 순서는 쓰지 않는다 — 무엇이 있는지는 시스템이 알고, 어떤 순서로 보일지는 이 화면이 정한다.
    /// 그래서 진열 규칙을 바꿀 때 시스템이나 인스펙터를 건드릴 필요가 없다.
    ///
    /// 인스펙터에서 칸을 비워둔 채로 두면 null이 섞여 들어오므로 여기서 걸러낸다.
    /// </summary>
    private void BuildSortedItems(IReadOnlyList<ShopItemDefinition> catalog)
    {
        _sortedItems.Clear();
        if (catalog == null)
            return;

        for (int i = 0; i < catalog.Count; i++)
        {
            if (catalog[i] != null)
                _sortedItems.Add(catalog[i]);
        }
        _sortedItems.Sort(CompareForDisplay);
    }

    // 진열 규칙: 싼 것부터. 가격이 같으면 id 순으로 갈라 순서를 고정한다 —
    // List.Sort는 같은 값끼리의 원래 순서를 보장하지 않아, 기준이 가격 하나뿐이면
    // 가격이 같은 상품들의 앞뒤가 실행할 때마다 달라질 수 있다.
    // 문화권에 따라 결과가 달라지지 않도록 문자열 비교는 Ordinal로 한다.
    private static int CompareForDisplay(ShopItemDefinition a, ShopItemDefinition b)
    {
        int byPrice = a.CurrentPrice.CompareTo(b.CurrentPrice);
        return byPrice != 0 ? byPrice : string.CompareOrdinal(a.id, b.id);
    }

    // 구매 버튼은 바로 사지 않고 설치 모드에 들어간다. 기획의 구매 시나리오가
    // "구매 버튼 → 설치 모드 → 설치 확정 시 재화 차감 및 설치"이기 때문이다. 취소하면 아무것도 바뀌지 않는다.
    private void TryPurchase(ShopItemDefinition item)
    {
        if (item == null)
            return;

        // 하트가 모자라면 모드에 들어가지 않는다. 확정 순간에 다시 확인하는 것은 ShopSystem이 한다.
        var hearts = HeartSystem.Instance;
        if (hearts == null || hearts.CurrentHearts < item.CurrentPrice)
            return;

        var placement = DecorationPlacementController.Instance;
        if (placement == null)
        {
            Debug.LogWarning(
                $"[{nameof(ShopPanelContentController)}] 씬에 {nameof(DecorationPlacementController)}가 없어 설치 모드에 들어갈 수 없음.",
                this
            );
            return;
        }

        // 하트 차감·소유 기록·놓인 목록·저장은 ShopSystem이 한 번에 처리한다 — 여기서 TrySpend를 직접 부르면
        // 하트만 빠져나가고 산 물건이 아무 데도 남지 않는다(배경 탭이 BackgroundSystem에 맡기는 것과 같은 구조).
        // 성공하면 OwnedChanged가 울려 Refresh와 장식 레이어 갱신으로 이어진다.
        placement.EnterInstall(
            item.decorationPrefab,
            item.PlacementTraits,
            spot =>
            {
                // 구매가 실제로 확정됐을 때만 확정음. 구매 버튼 자체는 설치 모드에 들어갈 뿐이라 클릭음이다(audio.md).
                if (ShopSystem.Instance != null && ShopSystem.Instance.TryBuyAndPlace(item, spot))
                    SfxPlayer.Play(SfxCue.Confirm);
            }
        );
    }

    private void UpdateTabVisuals()
    {
        ApplyTabVisual(_decorationTabImage, _mode == ShopMode.Decoration);
        ApplyTabVisual(_backgroundTabImage, _mode == ShopMode.Background);
    }

    // 탭을 바꿀 때만 불리므로 글자를 그때 찾는다(매 프레임이 아님).
    private void ApplyTabVisual(Image tab, bool active)
    {
        if (tab == null)
            return;
        tab.sprite = active ? _activeTabSprite : _inactiveTabSprite;
        var label = tab.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (label != null)
            label.color = active ? ActiveTabText : InactiveTabText;
    }

    private void OnHeartsChanged(int _) => Refresh();

    private void OnShopOwnedChanged() => Refresh();

    private void OnBackgroundStateChanged() => Refresh();

    private void OnActiveBackgroundChanged(string _) => Refresh();

    private void Refresh()
    {
        int hearts = HeartSystem.Instance != null ? HeartSystem.Instance.CurrentHearts : 0;
        if (_mode == ShopMode.Decoration)
        {
            foreach (var row in _decorationRows)
                row.Refresh(hearts);
        }
        else
        {
            foreach (var row in _backgroundRows)
                row.RefreshState();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_content == null)
            Debug.LogWarning($"[{nameof(ShopPanelContentController)}] _content가 비어 있음.", this);
    }
#endif
}
