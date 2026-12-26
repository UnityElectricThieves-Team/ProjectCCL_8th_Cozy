using UnityEngine;

/// <summary>
/// 상점에 진열되는 상품 하나의 "정의". 게임 내내 바뀌지 않는 카탈로그 데이터만 담는다 —
/// 저장·조회에 쓰는 안정적 <see cref="id"/>, 아이콘, 가격(하트),
/// 그리고 배경 상품이면 실제로 화면에 깔릴 프리팹(<see cref="backgroundPrefab"/>).
///
/// 표시 이름은 여기 담지 않고 번역 표에서 <see cref="NameKey"/>로 찾는다. 키를 id에서 만드는 것은
/// id가 저장 키라 한번 정하면 바뀌지 않기 때문이다 — 키 칸을 따로 두면 둘이 어긋날 수 있다.
///
/// 구매 여부 같은 플레이어별 런타임 상태는 여기 담지 않는다. ScriptableObject는 전역 공유 에셋이라
/// 플레이어마다 다른 값을 담을 수 없고, 에디터에서는 그 변경이 .asset 파일에 눌러앉기 때문이다.
/// "누가 무엇을 샀는가"는 별도 런타임 상태(산 id 집합)가 들고, 이 정의는 순수하게 읽기 전용으로 둔다.
///
/// 아이템 하나 = .asset 파일 하나. 우클릭 Create → Cozy/Shop/Shop Item.
///
/// 장식·배경 상품은 화면에 놓을 프리팹(<see cref="decorationPrefab"/>·<see cref="backgroundPrefab"/>)을 직접 참조한다. 프리팹이 지금
/// Resources 폴더에 있어도 경로로 읽지 않는다 — 참조로 물어야 프리팹을 옮기거나 이름을 바꿔도 연결이 끊기지 않는다.
/// </summary>
[CreateAssetMenu(menuName = "Cozy/Shop/Shop Item")]
public class ShopItemDefinition : ScriptableObject
{
    [Tooltip("저장·조회에 쓰는 안정적 식별자. 예: deco_wallclock. 한번 정하면 바꾸지 않는다.")]
    public string id;

    /// <summary>번역 표에서 상품 이름을 찾는 stringID. 예: UIShop.item.deco_wallclock</summary>
    public string NameKey => "UIShop.item." + id;

    [Tooltip("상품 아이콘(png import된 Sprite).")]
    public Sprite icon;

    [Tooltip(
        "출시 가격(하트 수). 에디터와 Development Build는 이 값 대신 GameBalance의 테스트 가격을 쓴다. 기준은 장식배경 시트(.claude/rules/unity/decoration-placement.md)."
    )]
    public int price;

    /// <summary>지금 빌드에서 구매에 드는 하트 수. 가격을 보여 주거나 빼는 곳은 <see cref="price"/>가 아니라 이 값을 쓴다.</summary>
    public int CurrentPrice => GameBalance.TestShopPrice ?? price;

    [Tooltip(
        "배경 전용. 사용 중일 때 화면에 깔리는 프리팹(Resources/Backgrounds/<이름>/background.prefab). 장식은 비워 둔다."
    )]
    public GameObject backgroundPrefab;

    [Tooltip(
        "장식 전용. 설치하면 화면에 놓이는 프리팹(Resources/Decorations/<이름>/decoration.prefab). 배경은 비워 둔다."
    )]
    public GameObject decorationPrefab;

    [Tooltip(
        "장식 전용. Floor = 바닥에 붙음, Anywhere = 우측 메뉴창 빼고 어디든. 기준은 기획자 아이템 리스트의 '바닥 부착 여부'(.claude/rules/unity/decoration-placement.md)."
    )]
    public DecorationPlacementKind placementKind = DecorationPlacementKind.Floor;

    [Tooltip(
        "장식 전용. 가구 위에 올리기에서 맡는 쪽. Prop = 가구 위에 올라가는 쪽, Support = 받치는 쪽. 정하지 않았으면 None."
    )]
    public DecorationSupportRole supportRole = DecorationSupportRole.None;

    [Tooltip(
        "Support 전용. 그림 상자의 위 끝에서 몇 px 아래가 물건이 놓이는 면인가. 원본 그림이 아니라 화면에 놓인 크기(베이스 px) 기준이다. 그림이나 프리팹 배율을 바꾸면 다시 맞춘다."
    )]
    public float surfaceInsetPx;

    /// <summary>배치 모드와 장식 레이어에 넘길 성질 묶음.</summary>
    public DecorationPlacementTraits PlacementTraits => new(placementKind, supportRole, surfaceInsetPx);

    /// <summary>
    /// 화면에 놓인 장식의 크기(월드 길이, 투명 여백 포함). 놓인 렌더러 없이 프리팹만으로 재는 곳이 모두 이 식을 쓴다.
    /// 프리팹이나 그림이 없으면 false — 화면에 그릴 수 없는 장식이라는 뜻이기도 하다.
    /// </summary>
    public bool TryGetDecorationSize(out Vector2 size)
    {
        size = default;
        if (decorationPrefab == null)
            return false;
        SpriteRenderer renderer = decorationPrefab.GetComponentInChildren<SpriteRenderer>();
        if (renderer == null || renderer.sprite == null)
            return false;

        Vector3 spriteSize = renderer.sprite.bounds.size;
        Vector3 scale = renderer.transform.lossyScale;
        size = new Vector2(spriteSize.x * Mathf.Abs(scale.x), spriteSize.y * Mathf.Abs(scale.y));
        return true;
    }
}
