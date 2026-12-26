using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// IHoverable 위에 알파 픽셀 검사를 얹는 데코레이터.
/// <see cref="InputInteractionManager"/>로부터 hover 진입을 받으면, 매 프레임 마우스 위치의 스프라이트
/// 알파를 검사해 불투명 픽셀일 때만 <see cref="_onOpaqueHoverEnter"/> / <see cref="_onOpaqueHoverExit"/>를 발사한다.
///
/// 사용 조건: 같은 GameObject에 <see cref="Collider2D"/>가 필요하고,
/// 검사 대상 sprite 텍스처는 임포트 설정에서 <b>Read/Write Enabled</b>가 켜져 있어야 한다 (GetPixel용).
/// Sprite Atlas에 담긴 그림이면 아틀라스 쪽도 Read/Write를 켜고(시트도 계속 켠다), Tight Packing·Allow Rotation은 끈다.
/// </summary>
[DisallowMultipleComponent]
public sealed class OpaqueHoverable : MonoBehaviour, IHoverable
{
    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    [SerializeField, Tooltip("비우면 Awake 시 Camera.main으로 폴백.")]
    private Camera _camera;

    [SerializeField, Range(0f, 1f), Tooltip("알파가 이 값보다 크면 불투명으로 판정. 픽셀 아트엔 0.1 정도면 충분.")]
    private float _alphaThreshold = 0.1f;

    [
        SerializeField,
        Tooltip(
            "호버 좌표 소스. 빌드의 투명 클릭-통과 창에선 Mouse.current가 freeze되므로 OS 커서 기반 좌표를 쓴다. 비우면 자동 탐색, 없으면 Mouse.current 폴백."
        )
    ]
    private WindowsCursorToUnityScreen _cursorSource;

    [Header("Events")]
    [SerializeField, Tooltip("매니저 hover ∧ 알파 불투명 진입 시 발사.")]
    private UnityEvent _onOpaqueHoverEnter;

    [
        SerializeField,
        Tooltip("opaque hover 종료 시 발사 — 콜라이더 밖으로 나가거나, 콜라이더 안의 투명 영역으로 이동했을 때.")
    ]
    private UnityEvent _onOpaqueHoverExit;

    // 매니저가 hover 통지한 상태 (Collider2D 안에 마우스 있음)
    private bool _physicalHover;

    // 마지막 알파 검사 결과
    private bool _alphaInside;

    // 외부에 enter 발사 후 exit 안 발사한 상태인지 — 재발사 방지
    private bool _firedEnter;

    // Camera.main 캐시 (매 프레임 GameObject.FindWithTag 회피)
    private Camera _resolvedCamera;

    /// <summary>지금 이 스프라이트의 불투명 픽셀 위에 커서가 있는가.
    /// enter를 쏜 뒤 exit를 쏘기 전까지 true다.
    ///
    /// 이벤트를 구독하지 않고 *지금 상태*만 필요한 쪽이 쓴다 — 클릭이 캐릭터를 향한 것인지 가리거나,
    /// 그 입력을 캐릭터 입력으로 셀지 판정할 때다. 이벤트 순서에 기대지 않는 단순 조회라
    /// 컴포넌트 실행 순서가 어떻든 같은 답이 나온다.</summary>
    public bool IsOpaqueHovered => _firedEnter;

    /// <summary><see cref="_onOpaqueHoverEnter"/>와 같은 순간에 울리는 C# 이벤트.
    /// 같은 캐릭터의 스크립트가 프리팹 배선 없이 구독하려고 둔다(인스펙터 UnityEvent는 그대로 쓴다).</summary>
    public event System.Action OpaqueHoverEntered;

    private void Awake()
    {
        if (_spriteRenderer == null)
            _spriteRenderer = GetComponent<SpriteRenderer>();
        _resolvedCamera = _camera != null ? _camera : Camera.main;
        if (_cursorSource == null)
            _cursorSource = FindFirstObjectByType<WindowsCursorToUnityScreen>();
    }

    // InputInteractionManager가 호출 — Collider2D 안으로 진입
    public void OnHoverEnter()
    {
        _physicalHover = true;
        Reevaluate();
    }

    // InputInteractionManager가 호출 — Collider2D 밖으로 이탈
    public void OnHoverExit()
    {
        _physicalHover = false;
        _alphaInside = false; // 다음 진입 시 재검사 강제
        Reevaluate();
    }

    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void Update()
    {
        // 콜라이더 밖이면 알파 검사도 의미 없음 — 매니저가 가장 빠른 컬링 이미 했음
        if (!_physicalHover)
            return;

        bool now = CheckAlphaAtMouse();
        if (now != _alphaInside)
        {
            _alphaInside = now;
            Reevaluate();
        }
    }

    private void Reevaluate()
    {
        bool fire = _physicalHover && _alphaInside;
        if (fire && !_firedEnter)
        {
            _firedEnter = true;
            _onOpaqueHoverEnter?.Invoke();
            OpaqueHoverEntered?.Invoke();
        }
        else if (!fire && _firedEnter)
        {
            _firedEnter = false;
            _onOpaqueHoverExit?.Invoke();
        }
    }

    private bool CheckAlphaAtMouse()
    {
        if (_spriteRenderer == null || _spriteRenderer.sprite == null)
            return false;

        Camera cam = _resolvedCamera != null ? _resolvedCamera : Camera.main;
        if (cam == null)
            return false;

        Vector2 mouseScreen;
        if (_cursorSource != null)
        {
            mouseScreen = _cursorSource.UnityScreenPosition;
        }
        else
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return false;
            mouseScreen = mouse.position.ReadValue();
        }
        Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, 0f));

        // 월드 → SpriteRenderer 로컬 (transform.localScale, 회전 모두 자동 보정됨)
        Vector2 local = _spriteRenderer.transform.InverseTransformPoint(mouseWorld);

        // flipX/flipY는 SpriteRenderer 옵션이라 transform 외부에서 따로 보정
        local = SpriteFlip.Apply(local, _spriteRenderer.flipX, _spriteRenderer.flipY);

        Sprite sp = _spriteRenderer.sprite;
        float ppu = sp.pixelsPerUnit;

        // 로컬(Unity 단위) → 스프라이트 내 픽셀 좌표 (좌하단 0,0 기준)
        // local * ppu = 픽셀 오프셋, + pivot = 스프라이트 좌하단 기준 픽셀
        float px = local.x * ppu + sp.pivot.x;
        float py = local.y * ppu + sp.pivot.y;

        return IsOpaqueAt(sp, new Vector2(px, py), _alphaThreshold);
    }

    /// <summary>스프라이트의 한 픽셀이 불투명한가. <paramref name="pixel"/>은 여백이 잘리기 전 칸의 왼쪽 아래를
    /// (0,0)으로 센다. 아틀라스에 담겼든 원본 시트든 같은 좌표를 쓴다.</summary>
    private static bool IsOpaqueAt(Sprite sp, Vector2 pixel, float alphaThreshold)
    {
        float px = pixel.x;
        float py = pixel.y;

        // 스프라이트 rect 밖이면 false (콜라이더 안이어도 스프라이트 영역 밖일 수 있음)
        if (px < 0f || py < 0f || px >= sp.rect.width || py >= sp.rect.height)
            return false;

        // Tight 패킹이나 회전된 패킹은 아틀라스 안의 픽셀 위치를 사각형으로 셀 수 없다(textureRect가 예외).
        // 그때는 콜라이더(그림 외곽선) 판정만으로 불투명으로 본다 — 아틀라스는 Tight Packing·Allow Rotation을 끈다.
        if (
            sp.packed && (sp.packingMode == SpritePackingMode.Tight || sp.packingRotation != SpritePackingRotation.None)
        )
            return true;

        // 아틀라스는 셀의 투명 여백을 잘라 담는다. textureRectOffset = 잘린 왼쪽·아래 여백,
        // textureRect = 텍스처(아틀라스나 시트) 안에 실제로 담긴 사각형. 잘린 여백이 없으면 offset은 0이다.
        Vector2 trimOffset = sp.textureRectOffset;
        Rect texRect = sp.textureRect;
        float lx = px - trimOffset.x;
        float ly = py - trimOffset.y;

        // 잘려 나간 여백이면 투명
        if (lx < 0f || ly < 0f || lx >= texRect.width || ly >= texRect.height)
            return false;

        int tx = Mathf.FloorToInt(texRect.x + lx);
        int ty = Mathf.FloorToInt(texRect.y + ly);

        Texture2D tex = sp.texture;
        if (tex == null)
            return false;
        if (tx < 0 || ty < 0 || tx >= tex.width || ty >= tex.height)
            return false;

        // 텍스처가 Read/Write 비활성이면 GetPixel이 UnityException — 호출 시점에 명확한 에러가 뜬다
        return tex.GetPixel(tx, ty).a > alphaThreshold;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (GetComponent<Collider2D>() == null)
        {
            Debug.LogWarning(
                $"[{nameof(OpaqueHoverable)}] '{name}' needs a Collider2D on this GameObject for InputInteractionManager to find it.",
                this
            );
        }
    }
#endif
}
