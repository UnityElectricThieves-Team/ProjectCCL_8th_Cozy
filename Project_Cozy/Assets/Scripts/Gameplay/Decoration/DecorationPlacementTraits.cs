/// <summary>
/// 장식을 놓을 때 알아야 하는 상품의 성질 묶음. 상품 정의(<c>ShopItemDefinition.PlacementTraits</c>)가 만들고 배치 모드와 장식 레이어가 읽는다.
/// Gameplay 장식 코드는 상점을 모르므로 상품 정의 대신 이것을 받는다.
/// </summary>
public readonly struct DecorationPlacementTraits
{
    public readonly DecorationPlacementKind Kind;
    public readonly DecorationSupportRole SupportRole;

    /// <summary>가구 전용. 그림 상자의 위 끝에서 몇 베이스 px 아래가 물건이 놓이는 면인가.</summary>
    public readonly float SurfaceInsetPx;

    public DecorationPlacementTraits(
        DecorationPlacementKind kind,
        DecorationSupportRole supportRole,
        float surfaceInsetPx
    )
    {
        Kind = kind;
        SupportRole = supportRole;
        SurfaceInsetPx = surfaceInsetPx;
    }

    /// <summary>
    /// Order in Layer에 더할 값. 소품은 자기를 받치는 가구와 그림이 겹치므로 가구보다 하나 앞에 그린다.
    /// 레이어와 고스트가 각자의 기본값에 더한다.
    /// </summary>
    public int SortingOffset => SupportRole == DecorationSupportRole.Prop ? 1 : 0;
}
