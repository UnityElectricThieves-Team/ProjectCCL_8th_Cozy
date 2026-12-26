using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 화면에 놓인 장식 하나를 그리는 데 필요한 것 — 어떤 프리팹을, 어느 자리(<see cref="DecorationSpot"/>: 가로 위치와 지면 위 높이)에.
/// 상점 데이터(<c>PlacedDecorationData</c>)를 직접 받지 않으려고 따로 둔다. 상품 id를 프리팹으로 바꾸는 일은 바인더가 한다.
///
/// <see cref="PlacedIndex"/>는 저장 목록에서의 칸 번호다. 배치 모드가 놓인 장식을 고르면 이 번호를 밖으로 돌려준다.
/// 바인더가 그릴 수 없는 장식을 건너뛰므로 레이어의 칸 번호와 저장 목록의 칸 번호가 다를 수 있어서 따로 싣는다.
///
/// <see cref="Traits"/>에서 그리기에 쓰는 것은 앞뒤 순서(소품은 가구보다 앞)뿐이다. 나머지는 이동 모드가 이 장식을 집거나
/// 다른 장식을 이 위에 올릴 때 돌려주려고 든다. 높이는 바인더가 이미 정리해 넣는다(바닥 장식은 0, 가구 위 소품은 가구 윗면).
/// </summary>
public readonly struct PlacedDecoration
{
    public readonly GameObject Prefab;
    public readonly DecorationSpot Spot;
    public readonly DecorationPlacementTraits Traits;
    public readonly int PlacedIndex;

    public PlacedDecoration(GameObject prefab, DecorationSpot spot, DecorationPlacementTraits traits, int placedIndex)
    {
        Prefab = prefab;
        Spot = spot;
        Traits = traits;
        PlacedIndex = placedIndex;
    }
}

/// <summary>가구 위의 소품 하나. 배치 모드가 가구와 함께 들고 다닐 고스트를 만드는 데 쓴다.</summary>
public readonly struct PropOnSupport
{
    public readonly GameObject Prefab;
    public readonly DecorationPlacementTraits Traits;

    /// <summary>가구 인스턴스 루트에서 소품 인스턴스 루트까지의 월드 간격.</summary>
    public readonly Vector3 OffsetFromSupport;

    public PropOnSupport(GameObject prefab, DecorationPlacementTraits traits, Vector3 offsetFromSupport)
    {
        Prefab = prefab;
        Traits = traits;
        OffsetFromSupport = offsetFromSupport;
    }
}

/// <summary>배치 모드가 겹침을 판정하고 올라갈 가구를 고르는 데 쓰는, 놓인 장식 하나의 월드 사각형과 성질.</summary>
public readonly struct PlacedObstacle
{
    public readonly Bounds Bounds;
    public readonly DecorationPlacementTraits Traits;
    public readonly int PlacedIndex;

    public PlacedObstacle(Bounds bounds, DecorationPlacementTraits traits, int placedIndex)
    {
        Bounds = bounds;
        Traits = traits;
        PlacedIndex = placedIndex;
    }
}

/// <summary>
/// 화면에 놓인 장식들을 그린다. 받은 목록대로 장식 프리팹을 만들어, 그림의 가로 중앙을 방 가운데 + 저장 거리에,
/// 그림의 아래 끝을 지면 + 저장 높이에 맞춘다. 기준은 적용된 뷰포트·방 가운데이고, 편집 중이면 프리뷰다 — 배경(<see cref="BackgroundStage"/>)과
/// 같은 속성(<see cref="ViewportScreenSettings.PreviewViewport"/>·<see cref="ViewportScreenSettings.PreviewRoomCenterX"/>)을 읽어 함께 움직인다.
/// 바닥 장식은 바인더가 높이 0을 주므로 지면에 붙는다. 이 레이어는 바닥/자유를 보지 않고, 역할(소품/가구)만 앞뒤 순서와 고르기에 쓴다.
///
/// 이 컴포넌트는 <b>상점을 모른다</b> — 무엇을 어디에 놓을지는 밖에서 <see cref="SetDecorations"/>로 넣어 준다
/// (배경의 <see cref="BackgroundStage"/>와 같은 자리). 그래야 이동·회수·제거 모드가 같은 레이어를 그대로 쓸 수 있다.
///
/// 목록이 바뀌면 인스턴스를 전부 지우고 다시 만든다. 바뀌는 순간이 배치 모드에서 무언가를 확정할 때뿐이라 드물고 개수도 적다.
/// 모드와 레이어는 놓인 장식을 저장 목록의 칸 번호(<see cref="PlacedDecoration.PlacedIndex"/>)로 가리킨다.
/// 모드 중에 저장 목록을 바꾸는 것은 모드 자신의 확정뿐이라, 고른 순간부터 확정까지 칸 번호가 바뀌지 않는다.
///
/// 배치 모드가 쓰는 렌더러 상태(호버 강조, 숨김, 앞으로 당기기)는 이 레이어가 들고 있다. 다시 만들 때(<see cref="Rebuild"/>)
/// 렌더러가 새로 생기므로, 상태를 두 클래스가 나눠 가지면 재생성 때 어긋난다. 강조·숨김은 다시 만들면 비우고, 앞으로 당기기는 지킨다.
/// 뷰포트가 다시 확정돼 자리를 다시 잡을 때(<see cref="Relayout"/>)도 숨김을 지킨다 — 들고 다니는 중에 원본이 나타나거나 장애물로 잡히지 않게.
///
/// 배치는 뷰포트가 적용될 때(<see cref="ViewportScreenSettings.ViewportConfirmed"/>), 편집 중 프리뷰가 바뀔 때
/// (<see cref="ViewportScreenSettings.PreviewChanged"/>), 목록이 바뀔 때만 다시 계산한다. 평소에 매 프레임 하는 일은 없다.
/// 프리뷰를 따라가는 것은 배경과 같은 판단이다 — 배경만 따라가면 장식이 옛 지면에 남아 배경 바닥과 어긋나 보인다.
/// 장식은 마스크로 자르지 않으므로, 프리뷰 밖에 걸친 장식도 보이다가 [저장]하거나 저장하지 않은 변경을 버릴 때 회수된다.
///
/// 지면 맞춤은 transform 위치가 아니라 그림의 아래 끝으로 한다. 장식마다 그림의 피벗이 달라서다(가구는 아래 끝, 임시 그림은 가운데).
/// 장식에는 콜라이더를 달지 않는다 — 이유는 .claude/rules/unity/decoration-placement.md.
///
/// 장식 레이어 프리팹 루트에 <see cref="DecorationBinder"/>와 함께 붙는다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DecorationLayer : MonoBehaviour
{
    // 놓인 장식의 Order in Layer. 캐릭터(0 이상)보다 뒤, 배경(-100)보다 앞.
    // 겹치게 놓이는 것은 가구와 그 위의 소품뿐이라, 소품만 하나 앞에 그린다(DecorationPlacementTraits.SortingOffset).
    private const int SORTING_ORDER = -50;

    // 이동·회수·제거 모드 동안의 Order in Layer. 캐릭터(각 캐릭터 프리팹의 Order in Layer)보다 앞, 들고 다니는 고스트(100)보다 뒤.
    // 캐릭터가 앞에서 알짱대 장식을 못 알아보는 일을 막는다(Figma 이동/회수/제거 모드 설명). 캐릭터 쪽 값은 건드리지 않는다.
    private const int BROUGHT_FORWARD_SORTING_ORDER = 50;

    private readonly List<PlacedDecoration> _decorations = new();
    private readonly List<SpriteRenderer> _instances = new();

    private Material _highlightMaterial; // 배치 모드 컨트롤러가 한 번 넘겨준다(만들고 지우는 것도 그쪽)
    private int _highlightedIndex = -1; // 강조하라고 받은 장식의 저장 목록 칸 번호

    // 지금 강조 중인 렌더러(가구면 위의 소품까지)와 강조 전 머티리얼. 강조를 풀 때 돌려준다.
    private readonly List<(SpriteRenderer renderer, Material original)> _highlighted = new();
    private bool _broughtForward;
    private int _hiddenIndex = -1; // 이동 모드가 들고 다니는 동안 감춘 장식의 저장 목록 칸 번호

    private ViewportScreenSettings _viewportSettings;
    private BaseSpaceCameraFitter _cameraFitter;

    private Rect _area; // 지금 따르는 뷰포트(적용된 뷰포트 또는 편집 프리뷰)의 월드 사각형 — 지면(아래 변)
    private float _roomCenterWorldX; // 지금 따르는 방 가운데의 월드 x — 가로 기준
    private bool _hasArea;

    private void Start()
    {
        // 프리팹은 씬 오브젝트를 인스펙터로 참조할 수 없고, 인스턴스에서 걸면 씬 override가 남는다.
        // 그래서 Start에서 한 번만 찾는다(BackgroundStage와 같은 방식).
        _viewportSettings = FindFirstObjectByType<ViewportScreenSettings>();
        _cameraFitter = FindFirstObjectByType<BaseSpaceCameraFitter>();

        if (_viewportSettings == null || _cameraFitter == null)
        {
            Debug.LogWarning(
                $"[{nameof(DecorationLayer)}] ViewportScreenSettings/BaseSpaceCameraFitter 없음 — 장식을 그리지 않습니다.",
                this
            );
            enabled = false;
            return;
        }

        _viewportSettings.ViewportConfirmed += OnViewportChanged;
        _viewportSettings.PreviewChanged += OnViewportChanged;

        // 초기 적용이 이미 끝난 뒤에 이 컴포넌트가 붙었을 수 있다(첫 확정 신호는 이미 지나갔으면 다시 오지 않는다).
        if (_viewportSettings.IsReady)
            OnViewportChanged(_viewportSettings.PreviewViewport);
    }

    private void OnDestroy()
    {
        if (_viewportSettings != null)
        {
            _viewportSettings.ViewportConfirmed -= OnViewportChanged;
            _viewportSettings.PreviewChanged -= OnViewportChanged;
        }
    }

    /// <summary>놓인 장식 목록을 통째로 바꾼다. 넘긴 목록은 복사해 두므로 호출한 쪽이 다시 써도 된다.</summary>
    public void SetDecorations(IReadOnlyList<PlacedDecoration> decorations)
    {
        _decorations.Clear();
        for (int i = 0; i < decorations.Count; i++)
            _decorations.Add(decorations[i]);
        Rebuild();
    }

    /// <summary>
    /// 지금 화면에 그려진 장식들을 results에 채운다(먼저 비운다). 배치 모드의 겹침 판정과 가구 찾기용.
    /// 매 프레임 할당을 피하려고 호출한 쪽의 리스트를 받는다.
    /// </summary>
    public void CollectObstacles(List<PlacedObstacle> results)
    {
        results.Clear();
        for (int i = 0; i < _instances.Count; i++)
        {
            SpriteRenderer renderer = _instances[i];
            if (renderer != null && renderer.enabled)
                results.Add(new PlacedObstacle(renderer.bounds, _decorations[i].Traits, _decorations[i].PlacedIndex));
        }
    }

    /// <summary>
    /// 월드 좌표 world가 어느 놓인 장식의 그림 사각형(투명 여백 포함) 안에 있는지 찾아 그 저장 목록 칸 번호를 돌려준다.
    /// 여러 개면 소품이 먼저고, 그다음은 목록의 마지막 것이다 — 가구를 나중에 놓았어도 위의 소품을 고를 수 있어야 한다. 그려지지 않은 장식은 건너뛴다. 배치 모드가 매 프레임 부르므로 할당하지 않는다.
    /// </summary>
    public bool TryFindAt(Vector2 world, out int placedIndex)
    {
        placedIndex = -1;
        for (int i = _instances.Count - 1; i >= 0; i--)
        {
            SpriteRenderer renderer = _instances[i];
            if (renderer == null || !renderer.enabled)
                continue;

            Bounds b = renderer.bounds;
            if (world.x < b.min.x || world.x > b.max.x || world.y < b.min.y || world.y > b.max.y)
                continue;

            bool isProp = _decorations[i].Traits.SupportRole == DecorationSupportRole.Prop;
            if (isProp || placedIndex < 0)
                placedIndex = _decorations[i].PlacedIndex;
            if (isProp)
                break;
        }
        return placedIndex >= 0;
    }

    /// <summary>호버 강조에 쓸 머티리얼을 넘긴다. 배치 모드 컨트롤러가 시작할 때 한 번 부른다.</summary>
    public void SetHighlightMaterial(Material material) => _highlightMaterial = material;

    /// <summary>
    /// 저장 목록 칸 번호 placedIndex의 장식을, 가구면 그 위의 소품까지 강조한다(-1이면 강조를 푼다) — 함께 옮겨지거나 치워질 것을 미리 보여 준다. 배치 모드가 매 프레임 부르므로,
    /// 지금과 같으면 아무것도 하지 않고 바뀔 때만 머티리얼을 갈아 끼운다.
    /// </summary>
    public void SetHighlighted(int placedIndex)
    {
        if (placedIndex == _highlightedIndex)
            return;

        ClearHighlight();
        if (placedIndex < 0 || _highlightMaterial == null)
            return;

        _highlightedIndex = placedIndex;
        for (int i = 0; i < _instances.Count; i++)
        {
            SpriteRenderer renderer = _instances[i];
            if (renderer == null || (_decorations[i].PlacedIndex != placedIndex && !IsPropOn(i, placedIndex)))
                continue;

            _highlighted.Add((renderer, renderer.sharedMaterial));
            renderer.sharedMaterial = _highlightMaterial;
        }
    }

    /// <summary>
    /// 놓인 장식을 모두 캐릭터 앞으로 당기거나(true) 평소 자리로 돌린다(false). 이동·회수·제거 모드 동안 켠다.
    /// 다시 만들어도(<see cref="Rebuild"/>) 이 상태를 지킨다.
    /// </summary>
    public void SetBroughtForward(bool forward)
    {
        if (_broughtForward == forward)
            return;
        _broughtForward = forward;

        for (int i = 0; i < _instances.Count; i++)
        {
            if (_instances[i] != null)
                _instances[i].sortingOrder = SortingOrderOf(i);
        }
    }

    /// <summary>
    /// 저장 목록 칸 번호 placedIndex의 장식을, 가구면 그 위의 소품까지 감춘다(-1이면 감춘 것을 되살린다). 이동 모드가 장식을 들고 다니는 동안 원본을 감춘다.
    /// 감춘 장식은 <see cref="CollectObstacles"/>·<see cref="TryFindAt"/>에서도 빠진다.
    /// </summary>
    public void SetHidden(int placedIndex)
    {
        if (placedIndex == _hiddenIndex)
            return;
        _hiddenIndex = placedIndex;
        Relayout();
    }

    /// <summary>
    /// 저장 목록 칸 번호 placedIndex의 장식(프리팹·자리·성질). 이동 모드가 같은 장식을 같은 종류로 들고 다니려고 쓴다.
    /// 프리팹이 없으면 false.
    /// </summary>
    public bool TryGetPlaced(int placedIndex, out PlacedDecoration placed)
    {
        int i = FindInstanceIndex(placedIndex);
        placed = i >= 0 ? _decorations[i] : default;
        return placed.Prefab != null;
    }

    /// <summary>저장 목록 칸 번호 placedIndex의 가구 위에 있는 소품들을 results에 채운다(먼저 비운다).</summary>
    public void CollectPropsOn(int placedIndex, List<PropOnSupport> results)
    {
        results.Clear();
        int support = FindInstanceIndex(placedIndex);
        if (support < 0 || _instances[support] == null)
            return;

        Vector3 origin = FindInstanceRoot(_instances[support].transform).position;
        for (int i = 0; i < _instances.Count; i++)
        {
            if (_instances[i] == null || !IsPropOn(i, placedIndex))
                continue;
            Vector3 offset = FindInstanceRoot(_instances[i].transform).position - origin;
            results.Add(new PropOnSupport(_decorations[i].Prefab, _decorations[i].Traits, offset));
        }
    }

    private int SortingOrderOf(int i) =>
        (_broughtForward ? BROUGHT_FORWARD_SORTING_ORDER : SORTING_ORDER) + _decorations[i].Traits.SortingOffset;

    // 레이어 칸 i의 장식이 저장 목록 칸 supportPlacedIndex의 가구 위에 있는가.
    // "대상 없음"과 "가구 없음"이 둘 다 -1이라, 번호만 비교하면 가구 위에 없는 장식이 모두 걸린다.
    private bool IsPropOn(int i, int supportPlacedIndex)
    {
        DecorationSpot spot = _decorations[i].Spot;
        return spot.HasSupport && spot.SupportPlacedIndex == supportPlacedIndex;
    }

    private void ClearHighlight()
    {
        for (int i = 0; i < _highlighted.Count; i++)
        {
            if (_highlighted[i].renderer != null)
                _highlighted[i].renderer.sharedMaterial = _highlighted[i].original;
        }
        _highlighted.Clear();
        _highlightedIndex = -1;
    }

    // 저장 목록 칸 번호 → 레이어 칸 번호. 장식은 수십 개 수준이고 바뀔 때만 불리므로 선형 탐색으로 충분하다.
    private int FindInstanceIndex(int placedIndex)
    {
        for (int i = 0; i < _decorations.Count; i++)
        {
            if (_decorations[i].PlacedIndex == placedIndex)
                return i;
        }
        return -1;
    }

    private void OnViewportChanged(RectInt viewportPx)
    {
        _area = _cameraFitter.BaseRectToWorld(viewportPx, _viewportSettings.BaseSpaceSize);
        // 방 가운데는 위치라 앵커를 거친다. 신호가 울릴 때는 이미 새 값이다. 배경과 같은 속성을 읽어야 함께 움직인다.
        _roomCenterWorldX = _cameraFitter.BaseXToWorldX(
            _viewportSettings.PreviewRoomCenterX,
            _viewportSettings.BaseSpaceSize
        );
        _hasArea = true;
        Relayout();
    }

    private void Rebuild()
    {
        // 강조한 렌더러는 곧 파괴된다. 머티리얼을 돌려줄 대상이 없어지므로 기록만 비운다.
        _highlighted.Clear();
        _highlightedIndex = -1;
        _hiddenIndex = -1;

        for (int i = 0; i < _instances.Count; i++)
        {
            if (_instances[i] != null)
                Destroy(_instances[i].gameObject);
        }
        _instances.Clear();

        for (int i = 0; i < _decorations.Count; i++)
        {
            GameObject prefab = _decorations[i].Prefab;
            SpriteRenderer renderer = null;
            if (prefab != null)
            {
                GameObject go = Instantiate(prefab, transform);
                renderer = go.GetComponentInChildren<SpriteRenderer>();
                if (renderer == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(DecorationLayer)}] 장식 프리팹 '{prefab.name}'에 SpriteRenderer가 없습니다.",
                        prefab
                    );
                    Destroy(go);
                }
                else
                {
                    renderer.sortingOrder = SortingOrderOf(i);
                    renderer.enabled = false; // 첫 배치가 끝나기 전에는 그리지 않는다
                }
            }
            _instances.Add(renderer); // 목록과 같은 순서를 지키려고 실패한 칸도 null로 둔다
        }

        Relayout();
    }

    // 뷰포트와 목록이 모두 있을 때만 그린다.
    private void Relayout()
    {
        for (int i = 0; i < _instances.Count; i++)
        {
            SpriteRenderer renderer = _instances[i];
            if (renderer == null)
                continue;

            if (!_hasArea || renderer.sprite == null)
            {
                renderer.enabled = false;
                continue;
            }

            // 그림의 가로 중앙과 아래 끝이 지금 월드 어디에 있는지 구해, 그만큼 장식 루트를 옮긴다.
            // renderer.bounds 대신 스프라이트의 로컬 bounds를 쓰는 이유: 꺼진 렌더러도 같은 값을 얻기 위해서다.
            Bounds local = renderer.sprite.bounds;
            Vector3 center = renderer.transform.TransformPoint(local.center);
            Vector3 bottom = renderer.transform.TransformPoint(new Vector3(local.center.x, local.min.y, 0f));

            // 저장 거리·높이는 길이라 PPU로만 나눈다. 기준점(방 가운데·지면)만 위치라 앵커를 거쳐 월드로 옮겨 두었다(viewport-coordinates.md).
            // 역식은 배치 컨트롤러의 UpdateGhost에 있다.
            DecorationSpot spot = _decorations[i].Spot;
            float ppu = _cameraFitter.PixelsPerUnit;
            float targetX = _roomCenterWorldX + spot.XFromRoomCenterPx / ppu;
            float targetBottomY = _area.yMin + spot.ElevationPx / ppu;
            Transform root = FindInstanceRoot(renderer.transform);
            Vector3 pos = root.position;
            pos.x += targetX - center.x;
            pos.y += targetBottomY - bottom.y;
            root.position = pos;

            renderer.enabled = _decorations[i].PlacedIndex != _hiddenIndex && !IsPropOn(i, _hiddenIndex);
        }
    }

    // 렌더러가 프리팹 루트의 자식에 있을 수도 있으니, 이 레이어 바로 아래의 오브젝트(=인스턴스 루트)를 찾는다.
    private Transform FindInstanceRoot(Transform t)
    {
        while (t.parent != null && t.parent != transform)
            t = t.parent;
        return t;
    }
}
