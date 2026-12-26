/// <summary>
/// 가구 위에 올리기에서 이 장식이 맡는 쪽. 상품 정의(<c>ShopItemDefinition.supportRole</c>)가 고른다.
/// 배치 종류(<see cref="DecorationPlacementKind"/>: 바닥/자유)와는 별개다 — 바닥 장식도 가구 위에 올라갈 수 있다.
///
/// 한 장식은 하나만 맡는다. 그래서 소품 위에 소품이 올라가는 여러 층은 생기지 않고, 회수·이동·앞뒤 순서가 모두 한 층을 전제로 한다.
/// 상품 에셋에는 정수로 저장되므로 값을 숫자로 못 박는다 — 순서를 바꾸거나 중간에 끼우면 이미 고른 상품의 역할이 바뀐다.
/// </summary>
public enum DecorationSupportRole
{
    /// <summary>올라가지도 받치지도 않는다. 다른 장식과 겹치면 놓을 수 없다.</summary>
    None = 0,

    /// <summary>소품. 가구(<see cref="Support"/>) 위에 올라갈 수 있다.</summary>
    Prop = 1,

    /// <summary>가구. 소품을 받친다.</summary>
    Support = 2,
}
