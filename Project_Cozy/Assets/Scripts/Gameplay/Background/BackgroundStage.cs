using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 배경 프리팹 하나를 뷰포트 아래 변에 깐다. 아트가 만든 배경 프리팹을 크기를 바꾸지 않고 그대로 쓰며,
/// 그림 전체의 아래 끝을 뷰포트 아래 변에, 가로 가운데를 <b>방 가운데</b>(<see cref="ViewportScreenSettings.RoomCenterX"/>)에 맞춘다.
/// 방 가운데는 뷰포트를 통째로 옮길 때만 따라가므로, 변을 끌어 크기를 바꾸면 그림은 제자리이고 마스크(창)만 바뀌어
/// 보이는 범위가 넓어지거나 좁아진다. 놓인 장식도 같은 방 가운데를 기준으로 놓여 함께 움직인다.
///
/// 예외는 아트가 Draw Mode를 <b>Sliced</b>로 고른 층이다. 아트가 9-slice 테두리로 늘일 곳을 정해 둔 그림이라,
/// 그 층의 가로 크기(<see cref="SpriteRenderer.size"/>의 x)만 뷰포트 폭에 맞춰 양 끝을 뷰포트 변에 붙인다. 세로는 아트 값 그대로다.
/// Sliced 층이 있는 프리팹은 가로 가운데를 방 가운데가 아니라 뷰포트 가운데에 맞춘다.
///
/// Draw Mode가 <b>Tiled</b>인 층은 타일 장수를 늘이거나 줄여 늘 뷰포트를 덮게 한다. 아트가 프리팹마다 타일을 몇 장 놓았는지에 따라
/// 배경 폭이 달라, 방 가운데가 뷰포트에서 멀어지면 좁은 배경부터 끝이 비던 것을 없애려는 것이다(2026-12-06 영상).
/// 무늬는 아트가 놓은 자리에서 타일 한 장 단위로만 옮기므로, 크기를 바꿔도 무늬는 제자리다.
///
/// 이 컴포넌트는 <b>배치만</b> 책임진다 — 어떤 프리팹을 깔지는 밖에서 <see cref="SetPrefab"/>으로 넣어 준다(상점·배경 시스템을 모른다).
/// 프리팹이 없으면 아무것도 그리지 않아 바탕화면이 그대로 비친다.
///
/// 아트 프리팹은 타일 개수가 고정이라 뷰포트보다 넓게 뻗어 있다. 창은 작업 영역 전체를 덮으므로 그대로 두면
/// 뷰포트 밖 바탕화면 위에도 배경이 그려진다. 그래서 뷰포트 크기의 SpriteMask를 하나 두고, 프리팹의 렌더러(파티클 포함)를
/// 그 안에서만 보이게 한다. 마스크 그림은 에셋으로 두지 않고 흰 텍스처로 만든다.
///
/// 배치는 뷰포트가 적용될 때(<see cref="ViewportScreenSettings.ViewportConfirmed"/>), 편집 중 프리뷰가 바뀔 때
/// (<see cref="ViewportScreenSettings.PreviewChanged"/>), 프리팹이 바뀔 때만 다시 계산한다. 프리뷰를 따라가는 것은
/// 기획 요청이다("뷰포트를 옮기는 즉시 배경도 같이") — 끄는 동안 저장했을 때의 배경을 미리 보여 준다.
/// 마스크는 프리뷰 뷰포트를, 그림의 가로는 프리뷰 방 가운데(<see cref="ViewportScreenSettings.PreviewRoomCenterX"/>)를 따른다.
/// 평소에 매 프레임 하는 일은 없다(프리팹 안의 파티클은 제 갈 길을 간다).
///
/// "항상 위"(<see cref="SettingsManager.AlwaysOnTop"/>)가 꺼져 있을 때만 보이는 배경이 클릭을 받는다. 그때는 클릭이 뒤의 창으로 가면
/// 게임이 그 창 뒤로 밀리기 때문이다. 켜져 있으면 밀릴 일이 없으므로 클릭을 통과시켜, 배경에 가려진 바탕화면을 누를 수 있게 한다.
/// <see cref="WindowManager"/>는 커서 아래 콜라이더 유무로 클릭 통과를 정하므로, 화면에 보이는 배경 사각형에 콜라이더 하나를
/// 맞춰 둔다. 아트 프리팹에는 여전히 콜라이더를 넣지 않는다 — 타일은 뷰포트 밖까지 뻗어 있다.
///
/// 설정의 "파티클 효과"(<see cref="SettingsManager.ParticleEffects"/>)가 꺼져 있으면 프리팹 안의 파티클 오브젝트를 끈다.
/// 렌더러만 끄면 보이지 않는 파티클을 계속 계산하므로 오브젝트째 끈다.
///
/// 배경 프리팹 루트에 붙는다.
/// </summary>
[DisallowMultipleComponent]
public sealed class BackgroundStage : MonoBehaviour
{
    // 마스크용 흰 사각형 스프라이트의 PPU. 텍스처 한 변과 같게 두면 스프라이트 한 장이 월드 1칸이라, 배율이 곧 크기가 된다.
    private const int MASK_SPRITE_SIZE = 4;

    // Tiled 층 하나가 아트가 놓은 그대로일 때의 모습. 무늬의 기준이라 프리팹을 만들 때 한 번만 잰다.
    private struct TiledLayer
    {
        public SpriteRenderer Renderer;
        public Vector3 AuthoredLocalPosition;
        public int AuthoredTileCount; // 아트가 놓은 폭이 타일 몇 장인가
        public float TileLocalWidth; // 타일 한 장의 렌더러 로컬 폭
    }

    private readonly List<SpriteRenderer> _spriteRenderers = new();
    private readonly List<SpriteRenderer> _slicedRenderers = new(); // 가로를 뷰포트 폭에 맞출 층(_spriteRenderers에도 들어 있다)
    private readonly List<TiledLayer> _tiledLayers = new(); // 타일 장수를 뷰포트에 맞출 층(_spriteRenderers에도 들어 있다)

    private readonly List<GameObject> _particleObjects = new(); // 아트가 켜 둔 파티클 오브젝트. 설정에 따라 끄고 켠다

    // 아트가 놓은 그대로일 때 그림 전체의 가로 가운데가 인스턴스 루트에서 얼마나 떨어져 있는가(월드 길이).
    // Tiled 층은 실행 중에 폭과 자리가 바뀌므로, 방 가운데 정렬은 매번 재지 않고 이 값으로 한다.
    private float _authoredCenterOffsetX;

    private SettingsManager _settings;
    private bool _blocksClicks; // "항상 위"가 꺼져 있어 배경이 클릭을 받아야 하는가
    private bool _showsParticles = true;
    private ViewportScreenSettings _viewportSettings;
    private BaseSpaceCameraFitter _cameraFitter;
    private SpriteMask _mask;
    private BoxCollider2D _clickArea; // 화면에 보이는 배경 사각형. 켜져 있으면 클릭이 뒤의 창으로 통과하지 않는다
    private Transform _inactiveHolder; // 프리팹을 꺼진 채로 만들기 위한 꺼진 부모
    private GameObject _instance;

    private Rect _area; // 지금 따르는 뷰포트(적용된 뷰포트 또는 편집 프리뷰)의 월드 사각형 — 마스크와 아래 끝
    private float _roomCenterWorldX; // 지금 따르는 방 가운데의 월드 x — 그림의 가로 가운데
    private bool _hasArea;

    private void Awake()
    {
        var maskObject = new GameObject("ViewportMask");
        maskObject.transform.SetParent(transform, false);
        _mask = maskObject.AddComponent<SpriteMask>();
        _mask.sprite = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0, 0, MASK_SPRITE_SIZE, MASK_SPRITE_SIZE),
            new Vector2(0.5f, 0.5f),
            MASK_SPRITE_SIZE
        );
        // 범위를 두지 않으면 씬의 모든 VisibleInsideMask 렌더러가 이 마스크를 탄다. 배경의 정렬 범위만 자르게 한다(SetPrefab에서 채움).
        _mask.isCustomRangeActive = true;
        _mask.enabled = false;

        var clickAreaObject = new GameObject("ClickArea");
        clickAreaObject.transform.SetParent(transform, false);
        _clickArea = clickAreaObject.AddComponent<BoxCollider2D>();
        _clickArea.enabled = false;

        var holderObject = new GameObject("InactiveHolder");
        holderObject.transform.SetParent(transform, false);
        holderObject.SetActive(false);
        _inactiveHolder = holderObject.transform;
    }

    private void Start()
    {
        // 프리팹은 씬 오브젝트를 인스펙터로 참조할 수 없고, 인스턴스에서 걸면 씬 override가 남는다.
        // 그래서 Start에서 한 번만 찾는다.
        _viewportSettings = FindFirstObjectByType<ViewportScreenSettings>();
        _cameraFitter = FindFirstObjectByType<BaseSpaceCameraFitter>();

        if (_viewportSettings == null || _cameraFitter == null)
        {
            Debug.LogWarning(
                $"[{nameof(BackgroundStage)}] ViewportScreenSettings/BaseSpaceCameraFitter 없음 — 배경을 그리지 않습니다.",
                this
            );
            enabled = false;
            return;
        }

        _settings = SettingsManager.Instance;
        if (_settings != null)
        {
            _blocksClicks = !_settings.AlwaysOnTop;
            _showsParticles = _settings.ParticleEffects;
            ApplyParticles(); // 이 Start보다 먼저 깔린 배경이 있을 수 있다
            _settings.Changed += OnSettingsChanged;
        }

        _viewportSettings.ViewportConfirmed += OnViewportChanged;
        _viewportSettings.PreviewChanged += OnViewportChanged;

        // 초기 적용이 이미 끝난 뒤에 이 컴포넌트가 붙었을 수 있다(첫 확정 신호는 이미 지나갔으면 다시 오지 않는다).
        if (_viewportSettings.IsReady)
            OnViewportChanged(_viewportSettings.PreviewViewport);
    }

    private void OnDestroy()
    {
        if (_settings != null)
            _settings.Changed -= OnSettingsChanged;
        if (_viewportSettings != null)
        {
            _viewportSettings.ViewportConfirmed -= OnViewportChanged;
            _viewportSettings.PreviewChanged -= OnViewportChanged;
        }
        if (_mask != null)
            Destroy(_mask.sprite); // 코드로 만든 스프라이트는 씬과 함께 정리되지 않는다
    }

    /// <summary>깔 배경 프리팹을 바꾼다. null이면 배경을 지운다.</summary>
    public void SetPrefab(GameObject prefab)
    {
        if (_instance != null)
            Destroy(_instance);
        _instance = null;
        _spriteRenderers.Clear();
        _slicedRenderers.Clear();
        _tiledLayers.Clear();
        _particleObjects.Clear();

        if (prefab != null)
        {
            // 첫 배치가 끝나기 전에는 그리지 않는다. 카메라가 프레이밍되기 전 몇 프레임 동안 엉뚱한 자리에 보이는 깜빡임을 막는다.
            // 꺼진 부모 아래에서 만들어 끈 뒤 옮긴다 — 켜진 채로 만들면 파티클의 Awake·자동 재생이 한 번 돌고 나서 꺼진다.
            _instance = Instantiate(prefab, _inactiveHolder);
            _instance.SetActive(false);
            _instance.transform.SetParent(transform, false);

            // 마스크가 배경의 정렬 범위만 자르도록 렌더러들의 Order in Layer 범위를 모은다. 배경은 Default 레이어만 쓴다(background.md).
            int minOrder = int.MaxValue,
                maxOrder = int.MinValue;
            var renderers = _instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                minOrder = Mathf.Min(minOrder, renderers[i].sortingOrder);
                maxOrder = Mathf.Max(maxOrder, renderers[i].sortingOrder);

                if (renderers[i] is SpriteRenderer sprite)
                {
                    sprite.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                    _spriteRenderers.Add(sprite);
                    if (sprite.drawMode == SpriteDrawMode.Sliced)
                        _slicedRenderers.Add(sprite);
                    else if (sprite.drawMode == SpriteDrawMode.Tiled && sprite.sprite != null)
                        AddTiledLayer(sprite, prefab);
                }
                else if (renderers[i] is ParticleSystemRenderer particle)
                {
                    particle.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                    if (particle.gameObject.activeSelf)
                        _particleObjects.Add(particle.gameObject);
                }
            }
            ApplyParticles();

            if (renderers.Length > 0)
            {
                // 마스크는 back보다 크고 front 이하인 Order를 자른다. back은 범위에 들지 않으므로 하나 아래로 둔다.
                int defaultLayer = SortingLayer.NameToID("Default");
                _mask.frontSortingLayerID = defaultLayer;
                _mask.backSortingLayerID = defaultLayer;
                _mask.frontSortingOrder = maxOrder;
                _mask.backSortingOrder = minOrder - 1;
            }

            if (_spriteRenderers.Count == 0)
                Debug.LogWarning(
                    $"[{nameof(BackgroundStage)}] 배경 프리팹 '{prefab.name}'에 SpriteRenderer가 없어 바닥을 맞출 수 없습니다.",
                    prefab
                );

            // 아트가 놓은 그대로의 가로 가운데를 Tiled 층이 바뀌기 전에 잰다.
            _authoredCenterOffsetX = 0f;
            if (MeasureSpriteRange(false, out float minX, out float maxX, out _, out _))
                _authoredCenterOffsetX = (minX + maxX) * 0.5f - _instance.transform.position.x;
        }

        Relayout();
    }

    // Changed는 어느 설정이 바뀌어도 울리므로 여기서 쓰는 값이 바뀌었을 때만 다시 맞춘다.
    private void OnSettingsChanged()
    {
        if (_showsParticles != _settings.ParticleEffects)
        {
            _showsParticles = _settings.ParticleEffects;
            ApplyParticles();
        }

        bool blocksClicks = !_settings.AlwaysOnTop;
        if (_blocksClicks == blocksClicks)
            return;
        _blocksClicks = blocksClicks;
        FitClickArea();
    }

    private void ApplyParticles()
    {
        for (int i = 0; i < _particleObjects.Count; i++)
            _particleObjects[i].SetActive(_showsParticles);
    }

    private void OnViewportChanged(RectInt viewportPx)
    {
        _area = _cameraFitter.BaseRectToWorld(viewportPx, _viewportSettings.BaseSpaceSize);
        // 방 가운데는 위치라 앵커를 거친다. 신호가 울릴 때는 이미 새 값이다(ViewportScreenSettings). 장식 레이어도 같은 속성을 읽는다.
        _roomCenterWorldX = _cameraFitter.BaseXToWorldX(
            _viewportSettings.PreviewRoomCenterX,
            _viewportSettings.BaseSpaceSize
        );
        _hasArea = true;
        Relayout();
    }

    // 뷰포트와 프리팹이 모두 있을 때만 그린다.
    private void Relayout()
    {
        _mask.enabled = _hasArea && _instance != null;
        if (!_mask.enabled)
        {
            if (_instance != null)
                _instance.SetActive(false);
            FitClickArea();
            return;
        }

        _mask.transform.position = new Vector3(_area.center.x, _area.center.y, _mask.transform.position.z);
        // 마스크는 이 오브젝트의 자식이라, 부모 배율로 나눠야 월드 크기가 뷰포트와 같아진다.
        Vector3 parentScale = transform.lossyScale;
        _mask.transform.localScale = new Vector3(_area.width / parentScale.x, _area.height / parentScale.y, 1f);

        // Sliced 층은 월드 폭이 뷰포트 폭과 같아지도록 가로 크기만 바꾼다. 배율로 나눠야 월드 폭이 된다.
        for (int i = 0; i < _slicedRenderers.Count; i++)
        {
            SpriteRenderer sliced = _slicedRenderers[i];
            float scaleX = Mathf.Abs(sliced.transform.lossyScale.x);
            if (scaleX <= 0f)
                continue;
            sliced.size = new Vector2(_area.width / scaleX, sliced.size.y);
        }

        // 그림 전체의 아래 끝을 뷰포트 아래 변에, 가로 가운데를 방 가운데에 맞추도록 인스턴스 루트를 옮긴다.
        // 가로는 아트가 놓은 그대로일 때 잰 가운데로 맞춘다 — Tiled 층이 실행 중에 폭을 바꿔도 그림이 따라 밀리지 않게 하려는 것이다.
        // Sliced 층이 있으면 가로는 그 층들의 지금 범위를 뷰포트 가운데에 맞춘다(폭이 뷰포트와 같으므로 양 끝이 뷰포트 변에 붙는다).
        // 아래 끝은 매번 잰다. Tiled 층은 가로만 바꾸므로 아래 끝에 영향이 없다.
        bool alignToViewport = _slicedRenderers.Count > 0;
        if (MeasureSpriteRange(alignToViewport, out float minX, out float maxX, out float minY, out _))
        {
            Vector3 pos = _instance.transform.position;
            float currentCenterX = alignToViewport ? (minX + maxX) * 0.5f : pos.x + _authoredCenterOffsetX;
            float targetCenterX = alignToViewport ? _area.center.x : _roomCenterWorldX;
            pos.x += targetCenterX - currentCenterX;
            pos.y += _area.yMin - minY;
            _instance.transform.position = pos;
        }

        // 루트가 자리를 잡은 뒤에 Tiled 층을 뷰포트에 맞춘다(층의 기준 자리가 루트를 따라 움직이므로).
        FitTiledLayers();
        FitClickArea();

        _instance.SetActive(true);
    }

    // 클릭 영역을 그림과 뷰포트가 겹치는 곳, 즉 화면에 보이는 배경에 맞춘다. 뷰포트가 배경보다 높으면 그 위 빈 곳은 계속 통과한다.
    private void FitClickArea()
    {
        _clickArea.enabled = false;
        if (!_blocksClicks || !_mask.enabled) // 마스크가 꺼져 있으면 보이는 배경이 없다
            return;
        if (!MeasureSpriteRange(false, out float minX, out float maxX, out float minY, out float maxY))
            return;

        Rect visible = Rect.MinMaxRect(
            Mathf.Max(minX, _area.xMin),
            Mathf.Max(minY, _area.yMin),
            Mathf.Min(maxX, _area.xMax),
            Mathf.Min(maxY, _area.yMax)
        );
        if (visible.width <= 0f || visible.height <= 0f)
            return;

        Transform areaTransform = _clickArea.transform;
        areaTransform.position = new Vector3(visible.center.x, visible.center.y, areaTransform.position.z);
        Vector3 scale = areaTransform.lossyScale;
        _clickArea.size = new Vector2(visible.width / scale.x, visible.height / scale.y);
        _clickArea.enabled = true;
    }

    // Tiled 층은 타일 장수를 늘이거나 줄여 늘 뷰포트를 덮게 한다. 뷰포트 밖은 마스크가 자른다.
    // 무늬는 아트가 놓은 자리에서 타일 한 장 단위로만 옮긴다 — 그래서 크기를 바꿔도 무늬는 제자리이고, 통째로 옮기면(방 가운데가 따라가면) 무늬도 따라간다.
    // 장수를 정수로만 쓰고 짝홀을 아트가 놓은 장수와 맞추면, Unity가 무늬를 어디서부터 까는지와 상관없이 타일 경계가 아트가 놓은 자리와 같다.
    private void FitTiledLayers()
    {
        for (int i = 0; i < _tiledLayers.Count; i++)
        {
            TiledLayer layer = _tiledLayers[i];
            SpriteRenderer renderer = layer.Renderer;
            Transform layerTransform = renderer.transform;
            float tileWorldWidth = layer.TileLocalWidth * Mathf.Abs(layerTransform.lossyScale.x);
            if (tileWorldWidth <= 0f)
                continue;

            // 피벗이 가운데가 아니면 폭을 바꿀 때 가운데가 밀리므로, 피벗과 가운데의 거리를 따로 계산한다.
            float pivotX = renderer.sprite.pivot.x / renderer.sprite.rect.width;
            Vector3 authoredPivot =
                layerTransform.parent != null
                    ? layerTransform.parent.TransformPoint(layer.AuthoredLocalPosition)
                    : layer.AuthoredLocalPosition;
            float authoredCenterX = authoredPivot.x + (0.5f - pivotX) * layer.AuthoredTileCount * tileWorldWidth;

            // 양옆에 한 장씩 여유를 두면, 가운데를 타일 반 장까지 옮겨도 뷰포트를 덮는다.
            int count = Mathf.CeilToInt(_area.width / tileWorldWidth) + 2;
            if (((count - layer.AuthoredTileCount) & 1) != 0)
                count++;
            int shift = Mathf.RoundToInt((_area.center.x - authoredCenterX) / tileWorldWidth);
            float centerX = authoredCenterX + shift * tileWorldWidth;

            renderer.size = new Vector2(count * layer.TileLocalWidth, renderer.size.y);
            Vector3 position = authoredPivot;
            position.x = centerX - (0.5f - pivotX) * count * tileWorldWidth;
            layerTransform.position = position;
        }
    }

    // 아트가 놓은 Tiled 층을 기록한다. 폭이 타일 몇 장으로 나눠떨어져야 무늬 자리를 지킬 수 있다.
    private void AddTiledLayer(SpriteRenderer renderer, GameObject prefab)
    {
        float tileLocalWidth = renderer.sprite.bounds.size.x;
        if (tileLocalWidth <= 0f)
            return;

        float tiles = renderer.size.x / tileLocalWidth;
        int count = Mathf.Max(1, Mathf.RoundToInt(tiles));
        if (Mathf.Abs(tiles - count) > 0.01f)
            Debug.LogWarning(
                $"[{nameof(BackgroundStage)}] 배경 프리팹 '{prefab.name}'의 Tiled 층 '{renderer.name}' 폭이 타일 {tiles:0.##}장이라 "
                    + $"정수 장수가 아닙니다. 무늬가 아트가 놓은 자리에서 조금 어긋날 수 있습니다.",
                prefab
            );

        _tiledLayers.Add(
            new TiledLayer
            {
                Renderer = renderer,
                AuthoredLocalPosition = renderer.transform.localPosition,
                AuthoredTileCount = count,
                TileLocalWidth = tileLocalWidth,
            }
        );
    }

    // 스프라이트들을 합친 그림이 지금 월드 어디에 있는지 잰다. 파티클은 넣지 않는다 — 떠다니는 것이라 바닥의 기준이 될 수 없다.
    // slicedOnlyForX면 가로 범위는 Sliced 층만으로 잰다(세로 범위는 늘 모든 층으로).
    // renderer.bounds 대신 로컬 사각형을 직접 구하는 이유: 꺼진 오브젝트에서도 같은 값을 얻기 위해서다.
    private bool MeasureSpriteRange(bool slicedOnlyForX, out float minX, out float maxX, out float minY, out float maxY)
    {
        minX = float.MaxValue;
        maxX = float.MinValue;
        minY = float.MaxValue;
        maxY = float.MinValue;
        for (int i = 0; i < _spriteRenderers.Count; i++)
        {
            SpriteRenderer renderer = _spriteRenderers[i];
            if (renderer.sprite == null)
                continue;
            bool countsForX = !slicedOnlyForX || renderer.drawMode == SpriteDrawMode.Sliced;

            // 층이 돌아가 있으면 min·max 두 점만으로는 범위가 틀리므로 네 모서리를 모두 옮긴다.
            Rect local = LocalRect(renderer);
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector3(
                    (c & 1) == 0 ? local.xMin : local.xMax,
                    (c & 2) == 0 ? local.yMin : local.yMax,
                    0f
                );
                Vector3 p = renderer.transform.TransformPoint(corner);
                if (countsForX)
                {
                    minX = Mathf.Min(minX, p.x);
                    maxX = Mathf.Max(maxX, p.x);
                }
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }
        }
        return minY != float.MaxValue;
    }

    // 렌더러가 실제로 그리는 사각형(렌더러 로컬 좌표). Simple은 스프라이트 크기 그대로이고,
    // Sliced·Tiled는 renderer.size만큼 그리므로 sprite.bounds를 쓰면 원본 그림 크기로 잘못 잡힌다.
    private static Rect LocalRect(SpriteRenderer renderer)
    {
        Sprite sprite = renderer.sprite;
        if (renderer.drawMode == SpriteDrawMode.Simple)
        {
            Bounds b = sprite.bounds;
            return new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
        }

        // 피벗은 그림 안의 비율 위치라, 늘린 크기에도 같은 비율로 걸린다.
        Vector2 size = renderer.size;
        Vector2 pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
        return new Rect(-pivot.x * size.x, -pivot.y * size.y, size.x, size.y);
    }
}
