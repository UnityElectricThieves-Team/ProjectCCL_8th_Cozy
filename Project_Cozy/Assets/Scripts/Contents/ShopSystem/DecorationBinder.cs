using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="ShopSystem"/>에 저장된 "놓인 장식" 목록을 <see cref="DecorationLayer"/>에 이어 주는 얇은 바인더.
/// 상품 id를 장식 프리팹으로 바꿔 넘긴다. 지금 상점 목록에 없는 id나 프리팹이 비어 있는 상품은 건너뛴다 —
/// 저장 데이터는 지우지 않으므로, 그 상품이 다시 생기면 저절로 다시 보인다.
///
/// 레이어(<see cref="DecorationLayer"/>)는 상점을 모르고 그리기만 책임진다. 상점 쪽 상태를 아는 것은 이 컴포넌트뿐이라,
/// 배경의 <see cref="BackgroundBinder"/>와 같은 자리다.
///
/// 부팅 복원은 <see cref="ShopSystem"/>이 이벤트를 쏘지 않으므로, Start에서 현재 목록을 한 번 직접 읽는다.
/// 장식 레이어 프리팹 루트에 <see cref="DecorationLayer"/>와 함께 붙는다.
///
/// 그래픽 탭의 [저장]으로 화면을 저장하거나 저장하지 않은 변경(뷰포트·줌)을 버리면(<see cref="ViewportScreenSettings.Committed"/>) 지금 뷰포트에 온전히 들어가지 않는 장식을
/// 인벤토리로 회수한다. 뷰포트를 줄인 경우와 전체 크기(줌)를 키운 경우가 모두 여기로 온다. 판정에 장식 그림의 크기가 필요한데, 상품 id를 프리팹으로 바꾸는 곳이 여기라 여기서 한다.
/// 판정 상자는 설치 모드와 같은 그림 전체(투명 여백 포함)다. 회수할 것이 있는지 먼저 묻는 확인 팝업은 [저장] 버튼 쪽이 띄우고,
/// 그 판단에 쓸 <see cref="WouldRecallOnSave"/>만 여기서 답한다 — 물어본 것과 실제로 회수하는 것이 어긋나지 않게 같은 판정을 쓴다.
///
/// 장식의 지면 위 높이는 여기 <see cref="ElevationOf"/> 한 곳에서 정리한다 — 가구 위 소품이면 가구에서 구하고, 바닥 장식이면 저장 값과 상관없이 0이다.
/// 종류의 주인은 저장 값이 아니라 상품 정의라서, 종류를 바닥으로 되돌린 상품이 떠 있게 그려지면 안 된다. 소품 높이를 가구에서 매번 구하는 것도 같은 이유다 —
/// 가구의 윗면 높이나 그림을 고쳐도 소품이 뜨거나 파묻히지 않는다.
/// 그래서 레이어는 정리된 높이만 받아 바닥/자유를 보지 않고(이동 모드가 집을 때 돌려주려고 들고만 있다),
/// 회수 판정도 높이는 같은 정리를 거친다. <see cref="ShopSystem"/>은 바닥/자유를 모르고, 소품이 가구 위에 있는지만 역할로 정한다.
///
/// 자리는 둘 다 기준점에서 잰 길이다 — 가로는 방 가운데(<see cref="ViewportScreenSettings.RoomCenterX"/>)에서, 높이는 지면(뷰포트 아래 변)에서.
/// 배경도 같은 기준으로 놓여, 뷰포트를 통째로 옮기면 함께 따라가고 크기를 바꾸면 함께 제자리다.
///
/// 옛 파일은 가로를 베이스 공간의 절대 위치로 저장했다. 뷰포트가 처음 준비될 때(이미 준비됐으면 Start에서, 아니면 첫
/// <see cref="ViewportScreenSettings.ViewportConfirmed"/>에서) 그 순간의 방 가운데를 기준으로 한 번 바꾸게 한다
/// (<see cref="ShopSystem.ConvertLegacyAbsoluteX"/>). 방 가운데는 그보다 먼저 정해진다(뷰포트 정책의 Start). 그래서 Start에는 회수용 <c>Committed</c> 구독과 별개로,
/// 첫 확정에서 한 번만 쓰고 푸는 구독이 있다. 바꾸기 전 항목은 그리지도 회수하지도 않는다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(DecorationLayer))]
public sealed class DecorationBinder : MonoBehaviour
{
    // 회수 판정의 위쪽 비교에만 두는 여유(베이스 px). 놓을 때는 월드 실수로, 회수할 때는 베이스 px로 계산해서
    // 뷰포트 위쪽 끝에 딱 붙여 초록으로 놓은 장식이 뷰포트를 바꾸지 않고 [저장]만 눌러도 회수되는 일을 막는다.
    // "밖으로 이만큼 더 나가야 회수"하는 쪽이다. 높이가 실수로 계산되는 장식(자유 장식과 가구 위 소품)의 위쪽에만 둔다 — 좌우 비교와 바닥에 놓인 바닥 장식은 여유 없이 그대로다.
    private const float TOP_RECALL_MARGIN_PX = 0.5f;

    private readonly List<PlacedDecoration> _buffer = new();

    private DecorationLayer _layer;
    private ShopSystem _system;
    private ViewportScreenSettings _viewportSettings;
    private BaseSpaceCameraFitter _cameraFitter;

    private RectInt _savedViewport; // 회수 판정 중인 새 뷰포트(베이스 공간 px)
    private Predicate<int> _isOutsideSavedViewport;
    private Action<RectInt> _onFirstViewportConfirmed;

    private void Awake()
    {
        _layer = GetComponent<DecorationLayer>();
        _isOutsideSavedViewport = IsOutsideSavedViewport;
        _onFirstViewportConfirmed = OnFirstViewportConfirmed;
    }

    private void Start()
    {
        // ShopSystem은 실행 순서 -100이라 이 시점엔 Awake(저장 파일 복원)를 마쳤다.
        _system = ShopSystem.Instance;
        if (_system == null)
        {
            Debug.LogWarning(
                $"[{nameof(DecorationBinder)}] 씬에 {nameof(ShopSystem)}이 없어 장식을 연결하지 못했습니다.",
                this
            );
            enabled = false;
            return;
        }

        // 프리팹이라 씬 오브젝트를 인스펙터로 잇지 못한다 — DecorationLayer와 같이 Start에서 한 번 찾는다.
        _viewportSettings = FindFirstObjectByType<ViewportScreenSettings>();
        _cameraFitter = FindFirstObjectByType<BaseSpaceCameraFitter>();

        _system.OwnedChanged += Apply;
        Apply();

        if (_viewportSettings != null)
        {
            // 옛 가로 위치 변환은 뷰포트가 준비된 뒤에만 한다 — 그 전에는 방 가운데가 아직 정해지지 않아 엉뚱한 기준으로 바뀐다.
            if (_viewportSettings.IsReady)
                ConvertLegacyX();
            else
                _viewportSettings.ViewportConfirmed += _onFirstViewportConfirmed;
        }

        if (_viewportSettings != null && _cameraFitter != null)
            _viewportSettings.Committed += OnViewportCommitted;
        else
            Debug.LogWarning(
                $"[{nameof(DecorationBinder)}] ViewportScreenSettings/BaseSpaceCameraFitter 없음 — 뷰포트를 줄여도 장식을 회수하지 않습니다.",
                this
            );
    }

    private void OnDestroy()
    {
        if (_system != null)
            _system.OwnedChanged -= Apply;
        if (_viewportSettings != null)
        {
            _viewportSettings.Committed -= OnViewportCommitted;
            _viewportSettings.ViewportConfirmed -= _onFirstViewportConfirmed;
        }
    }

    private void OnFirstViewportConfirmed(RectInt viewport)
    {
        _viewportSettings.ViewportConfirmed -= _onFirstViewportConfirmed;
        ConvertLegacyX();
    }

    // 지금 적용된 방 가운데를 기준으로 옛 항목을 바꾼다. 배경·레이어가 그리는 기준과 같은 값이다.
    private void ConvertLegacyX() => _system.ConvertLegacyAbsoluteX(_viewportSettings.RoomCenterX);

    private void OnViewportCommitted(RectInt viewport)
    {
        _savedViewport = viewport;
        _system.RecallPlaced(_isOutsideSavedViewport);
    }

    /// <summary>지금 화면 그대로 [저장]하면 인벤토리로 회수될 장식이 있는가. 아무것도 바꾸지 않는다.</summary>
    public bool WouldRecallOnSave()
    {
        if (_system == null || _viewportSettings == null || _cameraFitter == null)
            return false;
        _savedViewport = _viewportSettings.Viewport;
        for (int i = 0; i < _system.Placed.Count; i++)
            if (IsOutsideSavedViewport(i))
                return true;
        return false;
    }

    // 그림의 가로 중앙은 방 가운데에서 xFromRoomCenter만큼, 아래 끝은 지면(뷰포트 아래 변)에서 높이(ElevationOf)만큼 떨어져 있다.
    // 그래서 가로는 절대 위치로 되돌려 뷰포트 양 끝과, 세로는 "지면 위 높이 + 그림 높이"가 뷰포트 높이를 넘는지만 본다.
    // Committed가 울릴 때 RoomCenterX는 이미 저장한 방이다(ViewportScreenSettings).
    private bool IsOutsideSavedViewport(int placedIndex)
    {
        PlacedDecorationData placed = _system.Placed[placedIndex];
        if (placed.IsLegacyX)
            return false; // 변환은 뷰포트가 처음 준비될 때 끝나므로 실제로는 오지 않는다

        // 지금 그리지 않는 장식(상점에 없는 id, 빈 프리팹)은 크기를 알 수 없어 그대로 둔다 — 그리는 쪽과 같은 판단.
        ShopItemDefinition item = _system.FindDecoration(placed.itemId);
        if (item == null || !item.TryGetDecorationSize(out Vector2 size))
            return false;

        float halfWidthPx = size.x * BaseSpaceCameraFitter.PIXELS_PER_UNIT * 0.5f;
        float heightPx = size.y * BaseSpaceCameraFitter.PIXELS_PER_UNIT;

        float centerX = _viewportSettings.RoomCenterX + placed.xFromRoomCenter.Value;
        bool standsOnFloor =
            item.placementKind == DecorationPlacementKind.Floor && !_system.TryGetSupportIndex(placedIndex, out _);
        float topMarginPx = standsOnFloor ? 0f : TOP_RECALL_MARGIN_PX;
        return centerX - halfWidthPx < _savedViewport.xMin
            || centerX + halfWidthPx > _savedViewport.xMax
            || ElevationOf(placedIndex, item) + heightPx > _savedViewport.height + topMarginPx;
    }

    // 지면 위 높이를 정리하는 단 한 곳(클래스 주석). 가구는 다른 가구 위에 올라가지 않으므로 다시 부르는 것은 한 번뿐이다.
    // 손으로 고친 파일(음수·NaN)은 막지 않는다 — 게임이 그런 값을 쓰지 않는다.
    private float ElevationOf(int placedIndex, ShopItemDefinition item)
    {
        if (_system.TryGetSupportIndex(placedIndex, out int supportIndex))
        {
            ShopItemDefinition support = _system.FindDecoration(_system.Placed[supportIndex].itemId);
            support.TryGetDecorationSize(out Vector2 supportSize);
            float supportTopPx =
                ElevationOf(supportIndex, support) + supportSize.y * BaseSpaceCameraFitter.PIXELS_PER_UNIT;
            return DecorationSupportSnap.SurfaceY(supportTopPx, support.surfaceInsetPx);
        }
        return item.placementKind == DecorationPlacementKind.Floor ? 0f : _system.Placed[placedIndex].elevation;
    }

    private void Apply()
    {
        _buffer.Clear();
        IReadOnlyList<PlacedDecorationData> placed = _system.Placed;
        for (int i = 0; i < placed.Count; i++)
        {
            ShopItemDefinition item = _system.FindDecoration(placed[i].itemId);
            if (item == null || item.decorationPrefab == null)
                continue;
            if (placed[i].IsLegacyX)
                continue; // 뷰포트가 준비돼 옛 가로 위치를 바꾼 뒤에 그린다(바꾸면 OwnedChanged로 다시 온다)
            // 저장 목록의 칸 번호를 함께 싣는다. 건너뛴 칸이 있으면 레이어의 칸 번호와 달라지기 때문이다.
            _system.TryGetSupportIndex(i, out int supportIndex); // 가구 위가 아니면 -1
            var spot = new DecorationSpot(placed[i].xFromRoomCenter.Value, ElevationOf(i, item), supportIndex);
            _buffer.Add(new PlacedDecoration(item.decorationPrefab, spot, item.PlacementTraits, i));
        }
        _layer.SetDecorations(_buffer);
    }
}
