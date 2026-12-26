using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 모든 UI 패널의 베이스. 열기/닫기를 <see cref="CanvasGroup"/>으로 비파괴 처리한다.
/// 숨길 때 Destroy/SetActive(false) 대신 alpha=0 + 클릭 차단으로 끄므로
/// 재생성 비용이 없고 내부 상태(슬라이더 값 등)가 보존되며, 추후 페이드 연출 여지도 남는다.
/// 설정 등 구체 패널은 이 클래스를 상속해 내용물을 채운다.
///
/// 보이는지는 두 상태로 정한다 — 열려 있는가(<see cref="IsOpen"/>)와 잠시 숨겨졌는가(<see cref="SetSuspended"/>).
/// 장식 배치 모드처럼 패널을 닫지 않고 잠시 비켜 두는 경우가 있어서다. 숨김을 열림과 같은 값(알파)으로 표현하면,
/// 숨긴 동안 열린 패널이 "닫힌 패널"로 읽혀 열림 상태의 뜻이 깨진다.
/// 장식 이동·회수·제거 모드는 그 입력 대상이 들어 있는 패널을 남긴다(<see cref="VisibleDuringInventoryModes"/>).
///
/// 모달 패널(<see cref="IsModal"/>, 확인 팝업)이 떠 있는 동안 다른 패널은 보이되 조작되지 않는다(<see cref="SetBlocked"/>).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [
        SerializeField,
        Tooltip("켜면 이 패널이 열려 있는 동안 다른 패널을 열 수 없고, 열린 패널도 조작되지 않는다. 확인 팝업용.")
    ]
    private bool _isModal;

    [SerializeField]
    [Tooltip(
        "장식 이동·회수·제거 중에도 보임. 켜면 장식 이동·회수·제거 모드 동안 숨기지 않는다. 그 모드의 입력 대상이 들어 있는 패널(인벤토리, 수량 팝업)만 켠다. 설치 모드와 뷰포트 편집 중에는 그래도 숨는다."
    )]
    private bool _visibleDuringInventoryModes;

    private CanvasGroup _group;
    private bool _isOpen;
    private bool _isSuspended;
    private bool _isBlocked;

    /// <summary>열려 있는가. 잠시 숨겨져 있어도 열려 있으면 true다.</summary>
    public bool IsOpen => _isOpen;

    public bool IsModal => _isModal;

    /// <summary>장식 이동·회수·제거 모드 동안에도 숨기지 않는 패널인가. 숨길지는 <see cref="UIManager"/>가 정한다.</summary>
    public bool VisibleDuringInventoryModes => _visibleDuringInventoryModes;

    /// <summary>
    /// 지금 보이고 조작할 수 있는가 — 열려 있고, 잠시 숨겨지지 않았고, 모달에 막히지 않았다.
    /// <see cref="ApplyVisible"/>가 계산해 둔 값을 그대로 내보낸다. 호버 말풍선이 이 패널의 항목에 띄워도 되는지 볼 때 쓴다.
    /// </summary>
    public bool IsInteractable => _group != null && _group.interactable;

    /// <summary>
    /// 닫아도 되는지 묻는다. false를 돌려주면 <see cref="UIManager.Close"/>가 닫지 않는다.
    /// 저장하지 않은 변경이 있을 때 확인 팝업을 띄우려는 쪽이 건다. 그쪽이 팝업 확인 뒤 변경을 정리하고 다시 닫기를 부른다.
    /// X 버튼·ESC·메뉴 버튼이 모두 UIManager.Close를 지나므로 이 질문 하나로 세 경로가 다 막힌다.
    /// </summary>
    public Func<bool> CanClose;

    /// <summary>열린 직후 울린다. 패널은 CanvasGroup으로 숨겨 다시 열려도 OnEnable이 불리지 않으므로, 열 때마다 할 일이 있는 쪽이 듣는다.</summary>
    public event Action Opened;

    /// <summary>닫힌 직후 울린다. 확인 팝업이 "대답 없이 닫힘(ESC·X)"을 취소로 처리하는 데 쓴다.</summary>
    public event Action Closed;

    protected virtual void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        ApplyVisible(); // 기본은 닫힘 상태
    }

    /// <summary>
    /// 닫기(X) 버튼의 On Click에 인스펙터로 거는 진입점. 타깃은 패널 루트 자신이라
    /// 프리팹 안에서 배선이 완결된다(씬의 UIManager를 프리팹에서 참조할 수 없으므로).
    /// <see cref="Close"/>를 직접 걸면 UIManager의 열린 패널 목록에서 빠지지 않아
    /// ESC가 이미 닫힌 패널을 대상으로 헛 눌린다 — 반드시 이 메서드를 건다.
    /// </summary>
    public void RequestClose() => UIManager.Instance?.Close(this);

    public virtual void Open()
    {
        _isOpen = true;
        ApplyVisible();
        Opened?.Invoke();
    }

    public virtual void Close()
    {
        _isOpen = false;
        ApplyVisible();
        Closed?.Invoke();
    }

    /// <summary>열림 상태는 그대로 두고 잠시 숨기거나(true) 되살린다(false). <see cref="UIManager"/>가 부른다.</summary>
    public void SetSuspended(bool suspended)
    {
        _isSuspended = suspended;
        ApplyVisible();
    }

    /// <summary>보이는 채로 조작만 막거나(true) 푼다(false). 모달 팝업이 떠 있는 동안 <see cref="UIManager"/>가 부른다.</summary>
    public void SetBlocked(bool blocked)
    {
        if (_isBlocked == blocked)
            return;
        _isBlocked = blocked;
        ApplyVisible();
        TintAll(blocked);
    }

    // 막힌 패널 전체에 곱하는 색. 검은 막(알파 0.4)을 한 겹 덮은 것과 같은 밝기다.
    // 실제로 반투명 막을 덮지 않는 것은, 창이 바탕화면과 합성되어 그 자리에 바탕화면이 비치기 때문이다.
    private static readonly Color s_blockedTint = new Color(0.6f, 0.6f, 0.6f, 1f);
    private static readonly List<Selectable> s_selectables = new List<Selectable>();
    private static readonly List<Graphic> s_graphics = new List<Graphic>();

    // 컨트롤마다 Disabled Color로 흐리게 하면 버튼·스위치·글자의 진하기가 제각각이라 일부만 떠 보인다(QA 시트 36행).
    // 그래서 패널 안의 모든 그림과 글자에 같은 색을 곱한다. Graphic.color가 아니라 CanvasRenderer 색을 쓰므로
    // 글자 색을 코드로 바꾸는 곳(데모 잠금 버튼 등)과 섞이지 않는다. 모달이 뜨고 닫힐 때만 도는 드문 일이라 그때 찾는다.
    // CanvasGroup이 꺼지며 컨트롤이 스스로 거는 Disabled Color를 덮어써야 하므로 ApplyVisible 뒤에 부른다.
    private void TintAll(bool blocked)
    {
        GetComponentsInChildren(true, s_selectables);
        GetComponentsInChildren(true, s_graphics);
        foreach (var graphic in s_graphics)
        {
            Selectable owner = FindTintOwner(graphic);
            // 풀릴 때 컨트롤의 바탕은 그 컨트롤이 자기 상태(보통·꺼짐)의 색으로 스스로 되돌린다.
            if (!blocked && owner != null)
                continue;
            Color tint = blocked ? s_blockedTint : Color.white;
            // 원래 꺼져 있던 버튼(데모 잠금 등)은 막힌 동안에도 꺼진 것으로 보이게 한다.
            if (blocked && owner != null && !owner.interactable)
                tint *= owner.colors.disabledColor * owner.colors.colorMultiplier;
            graphic.CrossFadeColor(tint, 0f, true, false);
        }
        s_selectables.Clear();
        s_graphics.Clear();
    }

    /// <summary>이 그림을 바탕(targetGraphic)으로 삼아 Color Tint를 거는 컨트롤. 없으면 null.</summary>
    private static Selectable FindTintOwner(Graphic graphic)
    {
        foreach (var selectable in s_selectables)
        {
            if (selectable.targetGraphic == graphic && selectable.transition == Selectable.Transition.ColorTint)
                return selectable;
        }
        return null;
    }

    private void ApplyVisible()
    {
        if (_group == null)
            _group = GetComponent<CanvasGroup>();
        bool visible = _isOpen && !_isSuspended;
        _group.alpha = visible ? 1f : 0f;
        _group.interactable = visible && !_isBlocked;
        // 막힌 패널도 클릭은 받아 둔다 — 놓으면 그 클릭이 뒤의 캐릭터나 바탕화면으로 새어 나간다.
        _group.blocksRaycasts = visible;
    }
}
