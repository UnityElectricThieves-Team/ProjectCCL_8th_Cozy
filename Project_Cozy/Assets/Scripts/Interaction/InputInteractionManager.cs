// ============================================================
// InputInteractionManager
//
// 월드 2D 오브젝트 입력의 중앙 라우터. 매 프레임 마우스 화면 좌표를 월드로 바꿔
// Physics2D.OverlapPoint로 콜라이더를 모으고, sortingLayer→sortingOrder가 가장 위인
// 콜라이더 하나를 골라 그 콜라이더의 IClickable / IHoverable / IRightClickable /
// IShiftRightClickable로 호버·클릭·우클릭을 디스패치한다.
//
// 마우스 좌표는 투명 클릭-통과 창에서 Mouse.current가 freeze되므로
// WindowsCursorToUnityScreen(OS 커서 기반)를 우선 사용하고, 없으면 Mouse.current로 폴백한다.
// 한 프레임에 인터랙터블 하나만 승자. 각 인터페이스는 콜라이더의 첫 컴포넌트만 사용한다.
// uGUI 위에 포인터가 있으면(EventSystem.IsPointerOverGameObject) 월드 라우팅을 건너뛴다(UI 우선).
// WorldInputLock의 전체 잠금이 걸려 있어도 같은 방식으로 건너뛴다. 일부만 허용하는 잠금이면
// 후보를 고를 때 잠긴 후보를 건너뛰고 다음 후보를 고른다.
// ============================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class InputInteractionManager : MonoBehaviour
{
    [SerializeField]
    private Camera targetCamera;

    [SerializeField]
    private LayerMask interactableLayerMask = ~0;

    [SerializeField]
    private int maxOverlapHits = 5;

    [Tooltip(
        "When enabled, skips Physics2D overlap while the mouse pixel position is unchanged and no mouse button was pressed this frame. Turn off if interactables can move under a stationary cursor."
    )]
    [SerializeField]
    private bool _skipRescanWhenPointerUnchanged = true;

    [Tooltip(
        "호버 좌표 소스. 빌드의 투명 클릭-통과 창에선 Mouse.current가 freeze되므로 OS 커서 기반 좌표를 쓴다. 비우면 Awake에서 자동 탐색, 없으면 Mouse.current 폴백."
    )]
    [SerializeField]
    private WindowsCursorToUnityScreen _cursorSource;

    private Collider2D[] hitBuffer;
    private IHoverable currentHover;
    private IClickable currentClickable;
    private IShiftRightClickable currentShiftRightClickable;
    private IRightClickable currentRightClickable;
    private readonly Dictionary<Collider2D, CachedInteractable> interactableCache = new Dictionary<
        Collider2D,
        CachedInteractable
    >(256);

    private Vector2Int _lastPointerPixel;
    private bool _hasLastPointerPixel;

    private struct CachedInteractable
    {
        public IHoverable hoverable;
        public IClickable clickable;
        public IShiftRightClickable shiftRightClickable;
        public IRightClickable rightClickable;
        public Renderer renderer;
        public int sortingOrder;
        public int sortingLayerValue;
    }

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        maxOverlapHits = Mathf.Max(1, maxOverlapHits);
        hitBuffer = new Collider2D[maxOverlapHits];

        if (_cursorSource == null)
            _cursorSource = FindFirstObjectByType<WindowsCursorToUnityScreen>();
    }

    private void OnDisable()
    {
        interactableCache.Clear();
        _hasLastPointerPixel = false;
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void Update()
    {
        if (targetCamera == null || Mouse.current == null)
        {
            return;
        }

        // 포인터가 uGUI 위에 있으면(EventSystem 영역) 월드 콜라이더 라우팅을 건너뛴다.
        // UI를 누른 클릭이 뒤의 캐릭터로 새지 않도록. 단순 return이 아니라 현재 호버를 풀고
        // 다음 프레임에 강제 재스캔(_hasLastPointerPixel=false)되게 한다.
        // 월드 입력 전체 잠금(뷰포트 편집 등) 중에도 같은 처리 — 잠금이 풀리는 프레임에 커서가 멈춰 있어도 다시 스캔된다.
        // 일부만 허용하는 잠금(튜토리얼)은 여기서 쉬지 않고 아래 후보 고르기에서 거른다. 튜토리얼은 전체 잠금과 일부 허용을
        // 번갈아 걸므로, 일부 허용으로 바뀌는 프레임에는 이 분기가 _hasLastPointerPixel을 비워 둔 덕에 다시 스캔된다.
        if (
            WorldInputLock.IsFullyLocked
            || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        )
        {
            currentHover?.OnHoverExit();
            currentHover = null;
            currentClickable = null;
            currentShiftRightClickable = null;
            currentRightClickable = null;
            _hasLastPointerPixel = false;
            return;
        }

        var mouse = Mouse.current;
        var mouseScreen = ReadMouseScreenPosition(mouse);
        var pointerPixel = Vector2Int.FloorToInt(mouseScreen);
        var pointerMoved = !_hasLastPointerPixel || pointerPixel != _lastPointerPixel;
        var anyMousePress = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;

        IHoverable nextHover;
        IClickable nextClickable;
        IShiftRightClickable nextShiftRightClickable;
        IRightClickable nextRightClickable;

        if (_skipRescanWhenPointerUnchanged && _hasLastPointerPixel && !pointerMoved && !anyMousePress)
        {
            nextHover = currentHover;
            nextClickable = currentClickable;
            nextShiftRightClickable = currentShiftRightClickable;
            nextRightClickable = currentRightClickable;
        }
        else
        {
            _lastPointerPixel = pointerPixel;
            _hasLastPointerPixel = true;

            var mouseWorld = targetCamera.ScreenToWorldPoint(mouseScreen);
            var point2D = new Vector2(mouseWorld.x, mouseWorld.y);

            // 인터랙터블 레이어만, 트리거 포함 여부는 전역 Physics2D 설정을 따른다. 구조체라 할당이 없다.
            var filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = interactableLayerMask,
                useTriggers = Physics2D.queriesHitTriggers,
            };
            var hitCount = Physics2D.OverlapPoint(point2D, filter, hitBuffer);
            nextHover = null;
            nextClickable = null;
            nextShiftRightClickable = null;
            nextRightClickable = null;
            var bestSortingOrder = int.MinValue;
            var bestSortingLayerValue = int.MinValue;

            for (var i = 0; i < hitCount; i++)
            {
                var collider = hitBuffer[i];
                if (collider == null)
                {
                    continue;
                }

                // 일부만 허용하는 잠금이면 잠긴 후보는 건너뛰고 다음 후보를 고른다 — 허용된 대상이 잠긴 대상 뒤에 있어도 잡히게.
                if (WorldInputLock.IsLockedFor(collider.transform))
                {
                    continue;
                }

                var cached = GetOrCreateCachedInteractable(collider);
                var candidateHover = cached.hoverable;
                var candidateClickable = cached.clickable;
                var candidateShiftRightClickable = cached.shiftRightClickable;
                var candidateRightClickable = cached.rightClickable;
                if (
                    candidateHover == null
                    && candidateClickable == null
                    && candidateShiftRightClickable == null
                    && candidateRightClickable == null
                )
                {
                    continue;
                }

                var candidateSortingOrder = cached.sortingOrder;
                var candidateSortingLayerValue = cached.sortingLayerValue;

                var isBetter =
                    candidateSortingLayerValue > bestSortingLayerValue
                    || (
                        candidateSortingLayerValue == bestSortingLayerValue && candidateSortingOrder > bestSortingOrder
                    );

                if (!isBetter)
                {
                    continue;
                }

                bestSortingLayerValue = candidateSortingLayerValue;
                bestSortingOrder = candidateSortingOrder;
                nextHover = candidateHover;
                nextClickable = candidateClickable;
                nextShiftRightClickable = candidateShiftRightClickable;
                nextRightClickable = candidateRightClickable;
            }
        }

        if (!ReferenceEquals(nextHover, currentHover))
        {
            currentHover?.OnHoverExit();
            currentHover = nextHover;
            currentHover?.OnHoverEnter();
        }

        currentClickable = nextClickable;
        currentShiftRightClickable = nextShiftRightClickable;
        currentRightClickable = nextRightClickable;

        if (currentClickable != null && mouse.leftButton.wasPressedThisFrame)
        {
            currentClickable.OnClick();
        }

        var keyboard = Keyboard.current;
        if (mouse.rightButton.wasPressedThisFrame)
        {
            var shiftHeld = keyboard != null && keyboard.shiftKey.isPressed;
            if (shiftHeld)
                currentShiftRightClickable?.OnShiftRightClick();
            else
                currentRightClickable?.OnRightClick();
        }
    }

    // 호버 좌표 소스 선택: 빌드의 투명 클릭-통과 창에선 Mouse.current.position이 투명 픽셀 위에서 freeze되므로
    // OS 커서 기반(WindowsCursorToUnityScreen)을 우선 사용. 없거나 에디터면 Mouse.current로 폴백.
    private Vector2 ReadMouseScreenPosition(Mouse mouse)
    {
        if (_cursorSource != null)
            return _cursorSource.UnityScreenPosition;
        return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
    }

    private CachedInteractable GetOrCreateCachedInteractable(Collider2D collider)
    {
        if (interactableCache.TryGetValue(collider, out var cached))
        {
            return cached;
        }

        var renderer = collider.GetComponent<Renderer>();
        cached = new CachedInteractable
        {
            hoverable = collider.GetComponent<IHoverable>(),
            clickable = collider.GetComponent<IClickable>(),
            shiftRightClickable = collider.GetComponent<IShiftRightClickable>(),
            rightClickable = collider.GetComponent<IRightClickable>(),
            renderer = renderer,
            sortingOrder = renderer != null ? renderer.sortingOrder : 0,
            sortingLayerValue = renderer != null ? SortingLayer.GetLayerValueFromID(renderer.sortingLayerID) : 0,
        };

        interactableCache[collider] = cached;
        return cached;
    }
}
