using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// "화면 설정"(UserSettings.md §2.1.1)의 정책 레이어 — 정적 창 모델.
///
/// 창:          항상 한 모니터의 **작업 영역**(작업표시줄을 뺀 영역)에 놓인다. 설정에서 고른 모니터가 있으면
///              그 모니터(SetTargetWorkArea), 없으면 창이 지금 있는 모니터다. 평상시에는 크기도 위치도 변하지 않고,
///              ReadjustWindow()나 모니터 선택이 바뀔 때만 다시 잡는다.
/// 베이스 공간: 작업 영역을 **마스터 캔버스 기준 px**로 표현한 것. 폭은 항상 마스터 캔버스 폭이고,
///              높이는 작업 영역의 종횡비를 따른다. 화면에서는 베이스 px 하나가 (작업 영역 폭 / 마스터 캔버스 폭)
///              화면 px로 보인다 — UI의 CanvasScaler(기준 폭 일치, Match=Width)와 같은 배율이라, 어느 해상도에서든
///              월드와 UI가 같은 비율로 줄어든다. 이 클래스가 그 단위 정의의 유일한 원천이다
///              (RefreshBaseSpace). px→월드 환산(앵커·PPU)은 BaseSpaceCameraFitter가 든다.
/// 보이는 영역: 카메라가 실제로 비추는 베이스 공간의 오른쪽 아래 부분. 전체 크기(줌) z면 폭·높이가 베이스 공간의 1/z이다.
///              줌 1이면 베이스 공간 전체다. 좌표계는 그대로 두고 비추는 범위만 줄이므로, 저장된 위치(뷰포트·장식)는
///              줌과 무관하게 같은 값이다. 메뉴 바와 지면이 있는 오른쪽 아래 모서리가 기준점이다.
/// 뷰포트:      베이스 공간 안의 논리적 사각형. **렌더링 파라미터가 아니다** — 창을 줄이지도 화면을
///              잘라내지도 않는다. 캐릭터가 살 수 있는 영역이자 지면·회수 판정의 기준이다.
///              사용자가 고른 값(_viewport)과 지금 적용된 값(Viewport — 보이는 영역 안으로 맞춘 것)을 따로 든다.
///              줌이나 작업 영역이 바뀌어 잘려도 고른 값은 그대로라, 되돌리면 원래 뷰포트가 돌아온다.
/// 편집:        끄는 동안의 조정값은 프리뷰다(PreviewChanged). 핸들 UI와 배경·장식이 듣고 따라간다.
///              캐릭터·구름은 프리뷰를 듣지 않고 편집이 끝날 때의 ViewportConfirmed로 옮겨진다.
/// 미저장:      편집은 [완료]로 나오면 조정한 사각형을 화면에 적용하되 저장하지 않는다(EndEditKeepPreview).
///              미저장 뷰포트로 들고 있다가, 그래픽 탭의 [저장]이 파일에 남기고(Commit)
///              미저장 확인 팝업이 버려 저장한 뷰포트로 되돌린다(DiscardPendingViewport).
/// 방 가운데:   뷰포트와 별도로 드는 가로 기준점(베이스 공간 px, RoomCenterX). 배경 그림의 가로 가운데와 놓인 장식의 가로 위치가
///              이것을 기준으로 놓인다. **뷰포트를 통째로 옮길 때(MovePreviewViewport)만 같은 만큼 따라 움직이고**, 변을 끌어 크기를
///              바꾸거나 줌·창 다시 맞추기로 적용값이 잘릴 때는 그대로다 — 크기를 바꾸면 방은 제자리에 있고 보이는 범위만 바뀌게 하려는 것이다
///              (2026-11-14 수정요청 시트 4행 후속, .claude/rules/unity/viewport-coordinates.md). 사각형만으로는 "옮겼다"와 "한쪽 변을 끌었다"를
///              가를 수 없어 핸들이 옮김 여부를 메서드로 알린다. 뷰포트와 같은 미저장·저장·버리기를 타고, 미저장 판정에도 든다.
///              저장한 방 값이 없으면(옛 파일·파일 없음) Start가 그 순간 적용값의 가운데로 정해 곧바로 저장하게 한다.
///              이벤트를 울릴 때 RoomCenterX/PreviewRoomCenterX는 늘 이미 새 값이다 — 소비자는 이벤트 때 이 속성을 읽는다.
///
/// 이 모델을 고른 이유는 Docs/Development/WindowViewportUIArchitecture.md.
///
/// Win32를 모른다 — 창 배치·클릭 통과는 WindowManager에 위임(HWND 접점은 그쪽 한 곳).
/// 영속화도 모른다 — 확정 뷰포트는 ViewportSaved 구독 측(ViewportSaveBinder)이 저장하고,
/// 로드 시 SetViewport()로 주입한다(베이스 공간 밖 값은 자동 클램프). 작업 영역 px 단위로 저장된
/// 옛 값은 SetViewportFromWorkAreaPx()로 넣으면 여기서 환산한다 — 파일 버전은 모르고 단위만 안다.
/// </summary>
[DisallowMultipleComponent]
public class ViewportScreenSettings : MonoBehaviour
{
    /// <summary>뷰포트 최소 크기(베이스 공간 px) — 베이스 공간의 가로·세로 각각 1/4.
    /// Figma '화면 창 조정 이모저모'의 "해상도의 1/4"을 각 변의 1/4로 해석했다(넓이의 1/4이 아님).
    /// 베이스 공간은 작업 영역의 종횡비를 따르므로, 세로 최소값도 모니터에 따라 달라진다.</summary>
    public Vector2Int MinViewportSize => new Vector2Int(_baseSpaceSize.x / 4, _baseSpaceSize.y / 4);

    // 마스터 캔버스 폭(px). 베이스 공간의 폭이자 화면 배율의 분모다. GameScene의 UIRoot CanvasScaler
    // 기준 해상도 폭과 같아야 월드와 UI가 같은 배율로 줄어든다 — 씬 값은 인스펙터에서 바뀌므로 코드로
    // 강제하지 못한다. 규약은 .claude/rules/unity/viewport-coordinates.md.
    private const int MasterCanvasWidthPx = 3840;

    [Header("협력자")]
    [SerializeField]
    private WindowManager _windowManager;

    [SerializeField]
    private BaseSpaceCameraFitter _cameraFitter;

    [Header("뷰포트 (베이스 공간 px, 원점=좌하단)")]
    [SerializeField, Tooltip("시작 뷰포트. 크기가 0이면 베이스 공간 전체(기본값)로 시작")]
    private RectInt _viewport = new RectInt(0, 0, 0, 0); // 사용자가 고른 뷰포트. 보이는 영역보다 클 수 있다

    private RectInt _effectiveViewport; // 지금 적용된 뷰포트 = 미저장 뷰포트(없으면 _viewport)를 보이는 영역 안으로 맞춘 것
    private bool _usesDefaultViewport; // 사용자가 화면 크기를 저장한 적이 없다 — 늘 보이는 영역 전체를 쓴다
    private float _zoom = 1f; // 전체 크기
    private RectInt _visibleRect; // 카메라가 비추는 범위. 오른쪽 아래가 베이스 공간과 같고, 줌이 1보다 작으면 베이스 공간보다 넓다(x가 음수)
    private RectInt _previewViewport;
    private RectInt _pendingViewport; // [완료]로 나왔지만 아직 [저장]하지 않은 뷰포트. _viewport처럼 보이는 영역보다 클 수 있다
    private bool _hasPendingViewport; // 미저장 뷰포트 또는 미저장 방 가운데가 있는가 — 둘이 플래그 하나를 함께 쓴다(방만 바뀐 [저장]도 빠지지 않게)

    // 방 가운데(베이스 공간 px). 뷰포트의 저장·미저장·프리뷰와 짝을 이룬다.
    private float _roomCenterX;
    private float _pendingRoomCenterX;
    private float _previewRoomCenterX;
    private bool _hasRoomCenterX; // 저장한 방 값을 받았거나 Start가 정했는가
    private RectInt _baseSpaceScreenRect; // 작업 영역을 스크린 좌표(화면 px, Y 아래)로 표현한 것 — 창 배치용
    private Vector2Int _baseSpaceSize; // 베이스 공간 크기(마스터 캔버스 기준 px) — 폭은 항상 MasterCanvasWidthPx
    private bool _isEditing;
    private bool _ready; // 초기 적용 완료 전 API 호출 가드

    // 창을 놓을 작업 영역(스크린 좌표). 모니터를 골랐으면 그 모니터의 것이다. 없으면 창이 지금 있는 모니터를 읽는다.
    private RectInt _targetWorkArea;
    private bool _hasTargetWorkArea;
    private bool _relayoutAfterEdit; // 편집 중에 모니터가 바뀌어 편집이 끝나면 다시 배치해야 한다
    private Coroutine _verifyWindow;

    // ready 전에 작업 영역 px 단위로 들어온 뷰포트. 환산에 필요한 배율은 Start에서 작업 영역을 읽은 뒤에야
    // 알 수 있어 그때까지 따로 들고 있는다. _viewport에 섞어 두면 어느 단위인지 알 수 없어진다.
    private RectInt _pendingWorkAreaPx;
    private bool _hasPendingWorkAreaPx;

    /// <summary>지금 적용된 뷰포트(베이스 공간 px, 원점=좌하단). 저장하지 않은 뷰포트가 있으면 그것을, 없으면 저장한 뷰포트를
    /// 보이는 영역 안으로 맞춘 값이다.</summary>
    public RectInt Viewport => _effectiveViewport;

    /// <summary>편집 중 프리뷰 뷰포트. 편집 중이 아니면 Viewport와 동일.</summary>
    public RectInt PreviewViewport => _isEditing ? _previewViewport : _effectiveViewport;

    /// <summary>카메라가 비추는 범위(베이스 공간 px). 줌 1이면 베이스 공간 전체, 크면 그 오른쪽 아래 부분, 작으면 왼쪽·위로 더 넓다(x가 음수).
    /// 화면 전체가 이 사각형에 대응한다 — 화면 px와 베이스 px를 오갈 때 이걸 쓴다.</summary>
    public RectInt VisibleRect => _visibleRect;

    public bool IsEditing => _isEditing;

    /// <summary>지금 적용된 방 가운데(베이스 공간 px). 저장하지 않은 값이 있으면 그것, 없으면 저장한 값이다. 배경·장식의 가로 기준.</summary>
    public float RoomCenterX => _hasPendingViewport ? _pendingRoomCenterX : _roomCenterX;

    /// <summary>편집 중 프리뷰 방 가운데. 편집 중이 아니면 RoomCenterX와 동일 — PreviewViewport와 같은 짝.</summary>
    public float PreviewRoomCenterX => _isEditing ? _previewRoomCenterX : RoomCenterX;

    /// <summary>조정했지만 아직 저장하지 않은 뷰포트(또는 방 가운데)가 있는가. 설정 그래픽 탭의 미저장 판정에 들어간다.</summary>
    public bool HasPendingViewport => _hasPendingViewport;

    /// <summary>초기 적용 완료 여부. false 동안 EnterEdit/ReadjustWindow는 거부된다 — UI는 이걸로 버튼을 잠글 것.</summary>
    public bool IsReady => _ready;

    /// <summary>베이스 공간 크기(마스터 캔버스 기준 px). 폭은 항상 마스터 캔버스 폭이고 높이는 작업 영역의
    /// 종횡비를 따른다. 화면 px가 아니다 — 화면 px로 바꾸려면 Screen 크기와의 비율을 곱한다.</summary>
    public Vector2Int BaseSpaceSize => _baseSpaceSize;

    /// <summary>편집 중 프리뷰 변경 — 값이 실제로 바뀔 때만 울린다. 배경(BackgroundStage)·장식(DecorationLayer)이 듣고 따라간다.
    /// 캐릭터·구름은 듣지 않는다 — 끄는 동안 매 프레임 재배치하지 않고, 편집이 끝날 때의 ViewportConfirmed로 옮긴다.</summary>
    public event Action<RectInt> PreviewChanged;

    /// <summary>저장 확정 — ViewportSaveBinder가 구독해 영속화하는 지점. 실린 값은 사용자가 고른 뷰포트이고, 방 가운데는
    /// 울릴 때 이미 <see cref="RoomCenterX"/>에 들어 있다.
    /// 사용자가 설정 그래픽 탭에서 명시적으로 저장했을 때와, 방 시작값을 정한 실행(옛 파일·파일 없음)에 한 번 발행한다.
    /// 그 한 번에 실린 사각형은 사용자가 고른 값이 있었으면 그 값, 기본값으로 채웠으면 크기 0("기본 뷰포트를 쓴다")이다.
    /// 클램프로 값이 줄어든 것은 사용자의 뜻이 아니므로 발행하지 않는다 — 작은 화면에 한 번 열었다고 설정이 깎이면 안 된다.</summary>
    public event Action<RectInt> ViewportSaved;

    /// <summary>편집 모드 진입(true)/이탈(false) — 편집 UI 표시 토글 지점.</summary>
    public event Action<bool> EditModeChanged;

    /// <summary>화면이 저장한 상태가 된 직후, 지금 적용된 뷰포트로 울린다 — 그래픽 탭의 [저장](<see cref="Commit"/>)과
    /// 그래픽 탭의 미저장 변경을 버렸을 때(<see cref="DiscardPendingViewport"/>, 줌만 미저장이어도). 뷰포트를 줄였든 줌을 키웠든,
    /// 사용자가 저장한 화면 밖에 남은 장식을 회수하는 지점이다(DecorationBinder).</summary>
    public event Action<RectInt> Committed;

    /// <summary>뷰포트가 화면에 적용된 직후 — 시작 시 초기 적용, SetViewport, 편집 이탈([완료]), 미저장 뷰포트 저장·버리기, 창 재조정, 줌 변경 때마다 울린다.
    /// 실린 값은 저장하지 않은 뷰포트일 수 있다. 파일에 남았는지는 <see cref="ViewportSaved"/>가 알린다.
    /// 한 번만 울리는 "준비 완료" 신호가 아니다. 첫 확정이 이미 지났는지는 <see cref="IsReady"/>로 본다.
    /// 거주 영역(ViewportLivingAreaBinder)·배경 띠·장식 레이어가 구독한다.</summary>
    public event Action<RectInt> ViewportConfirmed;

    private IEnumerator Start()
    {
        // 인스펙터 미할당 배선 실수가 초기 적용 전체를 죽이지 않게 자동 탐색으로 보강.
        if (_windowManager == null)
            _windowManager = FindFirstObjectByType<WindowManager>();
        if (_cameraFitter == null)
            _cameraFitter = FindFirstObjectByType<BaseSpaceCameraFitter>();
        if (_cameraFitter == null)
            Debug.LogError(
                "[ViewportScreenSettings] BaseSpaceCameraFitter 없음 — 카메라 프레이밍 불가. "
                    + "메인 카메라에 BaseSpaceCameraFitter를 붙여주세요."
            );

        // WindowManager가 창 스타일·표시를 잡은 뒤에 작업 영역을 읽어야 안정적
        // (WindowManager.ApplyMaximizeAfterReady와 같은 이유의 지연).
        for (int i = 0; i < 10; i++)
            yield return null;

        ApplyScreenLayout();

        // 창 배치가 Screen 크기에 반영되는 것은 다음 프레임이다. 원래는 진단 로그를 찍으려고 둔 한 프레임이지만,
        // 뒤의 확정 신호가 이 한 프레임 늦게 울리는 데 기대는 곳이 없는지 확인하지 않아 타이밍을 그대로 둔다.
        yield return null;

        // 작업 영역 px 단위로 들어온 옛 값은 배율을 안 지금 환산한다. 클램프보다 먼저여야 한다 —
        // 클램프 뒤에 환산하면 다른 해상도에서 저장한 값이 베이스 공간을 넘칠 수 있다.
        if (_hasPendingWorkAreaPx)
        {
            _viewport = WorkAreaPxToBasePx(_pendingWorkAreaPx);
            _hasPendingWorkAreaPx = false;
        }

        // 크기 0 = "베이스 공간 전체" 기본값 (§2.1.1 뷰포트 기본값).
        // 저장된 값이 Awake에 주입돼 있으면(ViewportSaveBinder) 그 값이 살아남는다.
        if (_viewport.width <= 0 || _viewport.height <= 0)
        {
            _viewport = new RectInt(0, 0, _baseSpaceSize.x, _baseSpaceSize.y);
            _usesDefaultViewport = true;
        }

        RefreshEffectiveViewport();

        // 저장한 방 값이 없으면(옛 파일·파일 없음) 지금 적용된 뷰포트의 가운데로 정한다 — 업데이트 전에는 배경이 그 자리에 놓였으므로
        // 화면이 그대로다. 그 값은 줌·모니터에 따라 달라지므로 곧바로 저장해 고정한다. 기본값으로 채운 뷰포트는 크기 0으로 넘겨,
        // 기본 뷰포트가 지금처럼 실행할 때마다 그 순간의 베이스 공간 전체를 따르게 둔다.
        if (!_hasRoomCenterX)
        {
            _roomCenterX = _effectiveViewport.xMin + _effectiveViewport.width * 0.5f;
            _hasRoomCenterX = true;
            ViewportSaved?.Invoke(_usesDefaultViewport ? new RectInt(0, 0, 0, 0) : _viewport);
        }

        _ready = true;
        PublishViewportConfirmed();
    }

    private void OnDisable()
    {
        // 편집 중에 이 컴포넌트가 비활성화·파괴되면 클릭 통과가 정지된 채로 남아, 창이 화면 위 모든
        // 클릭을 영구히 흡수한다(사용자에게는 바탕화면이 잠긴 것과 같고 복구 수단은 강제 종료뿐이다).
        // 여기서 무조건 자기 정지를 푼다. Unity는 파괴 시에도 OnDisable을 먼저 부르므로 이 한 곳으로 두 경우가 덮인다.
        // 정지는 소유자별이라 다른 컴포넌트가 건 정지는 풀지 않는다. 걸지 않았을 때 풀어도 안전하다.
        //
        // _isEditing은 건드리지 않는다 — 이벤트 없이 조용히 내리면 편집 UI가 상태를 잘못 알게 된다.
        // 월드 입력 잠금도 같은 이유로 푼다 — 남으면 캐릭터·구름이 영영 반응하지 않는다.
        WorldInputLock.Release(this);
        if (_windowManager == null)
            return;
        _windowManager.ReleaseClickThroughSuspend(this);
        _windowManager.ReleaseResizeSuspend(this);
    }

    // ===== 외부 API =====

    /// <summary>저장한 뷰포트를 직접 설정(로드 경로). 보이는 영역 밖으로 나가는 부분은 적용할 때 맞춘다.
    /// 편집 중이면 값만 갱신하고 반영은 편집을 벗어날 때까지 미룬다. 저장하지 않은 뷰포트가 있으면 화면에는 그쪽이 적용된다.</summary>
    public void SetViewport(RectInt viewport)
    {
        // 뒤에 온 베이스 px 값이 이긴다 — 앞서 보류된 작업 영역 px 값을 Start가 또 환산해 덮지 않게.
        _hasPendingWorkAreaPx = false;

        _viewport = viewport;
        _usesDefaultViewport = false; // 크기 0이면 ready 전이므로 Start가 다시 정한다

        // ready 전엔 보이는 영역을 아직 모른다 — Start가 맞추고 적용한다.
        if (!_ready)
            return;

        RefreshEffectiveViewport();

        // 편집 중에는 진행 중인 프리뷰를 건드리지 않는다. 편집을 빠져나올 때
        // ExitEdit이 이 확정 값을 반영한다.
        if (_isEditing)
            return;

        PublishViewportConfirmed();
    }

    /// <summary>저장한 방 가운데(베이스 공간 px)를 넣는다 — ViewportSaveBinder의 로드 전용 입구.
    /// ready 전에만 받는다. 받지 않았으면 Start가 정한다(옛 파일·파일 없음). ready 뒤 호출은 경고 후 무시한다.</summary>
    public void SetRoomCenterX(float roomCenterX)
    {
        if (_ready)
        {
            Debug.LogWarning("[ViewportScreenSettings] 초기화 뒤 SetRoomCenterX 호출 — 무시. 로드 때만 부르세요.");
            return;
        }
        _roomCenterX = roomCenterX;
        _hasRoomCenterX = true;
    }

    /// <summary>작업 영역 px(옛 단위) 뷰포트를 설정한다. 베이스 px로 환산해 SetViewport와 같은 경로를 탄다.
    /// 환산 배율은 작업 영역을 읽은 뒤에야 알 수 있으므로 ready 전에는 보류했다가 Start에서 환산한다.
    /// 옛 파일이 저장된 기기의 해상도는 알 수 없어 현재 배율을 쓴다 — 같은 기기에서 이어 쓰는 경우 정확히 복원된다.</summary>
    public void SetViewportFromWorkAreaPx(RectInt workAreaPx)
    {
        if (!_ready)
        {
            _pendingWorkAreaPx = workAreaPx;
            _hasPendingWorkAreaPx = true;
            return;
        }
        SetViewport(WorkAreaPxToBasePx(workAreaPx));
    }

    /// <summary>
    /// "윈도우 크기 재조정" — 작업 영역을 다시 읽어 창과 카메라를 맞춘다.
    /// 모니터 해상도가 바뀌었거나 작업표시줄을 옮겼을 때 사용자가 직접 부르는 유일한 경로다
    /// (설정 그래픽 탭의 "화면 다시 맞추기" — GraphicsTabController.ReadjustWindow).
    /// 평상시에는 창이 저절로 바뀌지 않는다.
    ///
    /// 창 rect는 저장하지 않는다 — 작업 영역에서 언제든 다시 유도할 수 있는 값이라 저장하면
    /// 원본과 어긋날 위험만 생긴다. 부팅 때마다 Start가 같은 계산을 한다.
    /// </summary>
    public void ReadjustWindow()
    {
        if (!_ready)
        {
            Debug.LogWarning(
                "[ViewportScreenSettings] 초기화 전 ReadjustWindow 호출 — 무시. IsReady로 버튼을 잠그세요."
            );
            return;
        }

        Relayout();
    }

    /// <summary>
    /// 창을 놓을 작업 영역(스크린 좌표, 가상 바탕화면 기준)을 정한다 — 설정에서 고른 모니터의 작업 영역이다.
    /// 값을 넣는 쪽은 Gameplay의 MonitorApplier다(이 클래스는 설정을 모른다). 같은 값이면 아무 일도 하지 않는다.
    /// ready 전이면 들고 있다가 Start의 첫 배치에 쓴다. 편집 중이면 편집이 끝날 때 옮긴다 — 프리뷰가 옛 베이스 공간 기준으로 남지 않게.
    /// </summary>
    public void SetTargetWorkArea(RectInt workArea)
    {
        if (_hasTargetWorkArea && _targetWorkArea.Equals(workArea))
            return;
        _targetWorkArea = workArea;
        _hasTargetWorkArea = true;
        if (!_ready)
            return;
        if (_isEditing)
        {
            _relayoutAfterEdit = true;
            return;
        }
        Relayout();
    }

    // 창·카메라를 다시 놓고 뷰포트를 맞춘다. 작업 영역이 줄었으면 뷰포트가 보이는 영역을 넘칠 수 있다.
    // 적용하는 값만 줄이고 고른 값과 미저장 값은 그대로 둔다(큰 모니터로 돌아가면 원래 크기가 복원되어야 한다).
    private void Relayout()
    {
        ApplyScreenLayout();
        RefreshEffectiveViewport();
        PublishViewportConfirmed();
    }

    /// <summary>
    /// 전체 크기(줌)를 바꾼다. 범위는 GraphicsScaleSteps가 정하고, 여기서는 0으로 나누지 않게만 막는다.
    /// 카메라가 비추는 범위를 오른쪽 아래 기준으로 1/zoom배로 바꾸고(1보다 작으면 넓어진다), 뷰포트를 그 안으로 맞춰 <see cref="ViewportConfirmed"/>를 울린다.
    /// 줄어든 뷰포트는 저장하지 않는다 — 줌을 되돌리면 고른 뷰포트(미저장 뷰포트 포함)가 그대로 돌아온다(작업 영역이 바뀔 때와 같은 규칙).
    /// 값을 넣는 쪽은 Gameplay의 WorldZoomApplier다 — 이 클래스는 설정을 모른다.
    /// ready 전에 불리면 값만 들고 있다가 Start의 첫 적용에 쓴다.
    /// </summary>
    public void SetZoom(float zoom)
    {
        zoom = Mathf.Max(0.1f, zoom);
        if (Mathf.Approximately(_zoom, zoom))
            return;
        _zoom = zoom;
        if (!_ready)
            return;

        RefreshVisibleRect();
        FrameCamera();
        RefreshEffectiveViewport();
        if (_isEditing)
        {
            _previewViewport = ClampToVisible(_previewViewport);
            PreviewChanged?.Invoke(_previewViewport);
            return;
        }
        PublishViewportConfirmed();
    }

    /// <summary>화면 설정 진입 — 뷰포트 조정을 시작한다.
    /// 창과 카메라는 그대로다(이미 작업 영역 전체를 차지하고 비추고 있다).</summary>
    public void EnterEdit()
    {
        if (_isEditing)
            return;
        if (!_ready)
        {
            // 무음 무시 금지 (리뷰 합의: 큐잉보다 로그+거부 — 10프레임 뒤 갑자기 상태가 바뀌는 UX가 더 나쁨)
            Debug.LogWarning("[ViewportScreenSettings] 초기화 전 EnterEdit 호출 — 무시. IsReady로 버튼을 잠그세요.");
            return;
        }
        _isEditing = true;
        // 지금 화면에 적용된 뷰포트에서 시작한다. 저장하지 않은 조정이 있으면 그것이 적용돼 있으므로,
        // [완료] 뒤 다시 [조정]을 눌러도 손댄 것이 남아 있다.
        _previewViewport = _effectiveViewport;
        _previewRoomCenterX = RoomCenterX;

        if (_windowManager != null)
        {
            _windowManager.AcquireClickThroughSuspend(this); // 빈 공간에서도 핸들 드래그가 잡히게
            _windowManager.AcquireResizeSuspend(this); // OS 가장자리 리사이즈가 켜져 있다면 핸들 UI와 충돌 방지
        }
        // 핸들은 IMGUI라 월드 폴러의 "UI 위" 가드에 잡히지 않는다 — 핸들을 잡는 클릭이 뒤의 캐릭터로 새지 않게 막는다.
        WorldInputLock.Acquire(this);

        EditModeChanged?.Invoke(true);
        PreviewChanged?.Invoke(_previewViewport);
    }

    /// <summary>편집 중 프리뷰 갱신 — 변·모서리를 끌어 크기를 바꿀 때. 방 가운데는 그대로다. 이벤트만 발행한다.
    /// 핸들은 버튼을 누르고 있는 동안 매 프레임 부르므로, 값이 바뀌지 않았으면 울리지 않는다 — 듣는 배경·장식이 헛돌지 않게.</summary>
    public void SetPreviewViewport(RectInt viewport)
    {
        if (!_isEditing)
            return;
        ApplyPreview(ClampToVisible(viewport));
    }

    /// <summary>편집 중 프리뷰 갱신 — 뷰포트를 통째로 옮길 때. 맞춘 뒤 실제로 옮겨진 가로 거리만큼 방 가운데도 함께 옮긴다.
    /// 보이는 영역 끝에 걸려 창이 안 움직이면 방도 안 움직인다.</summary>
    public void MovePreviewViewport(RectInt viewport)
    {
        if (!_isEditing)
            return;
        RectInt clamped = ClampToVisible(viewport);
        _previewRoomCenterX += clamped.x - _previewViewport.x;
        ApplyPreview(clamped);
    }

    // 두 프리뷰 입구의 공통 단계. 사각형이 같으면 옮긴 거리도 0이라 방만 바뀌고 신호가 빠지는 일은 없다.
    private void ApplyPreview(RectInt clamped)
    {
        if (clamped.Equals(_previewViewport))
            return;
        _previewViewport = clamped;
        PreviewChanged?.Invoke(_previewViewport);
    }

    /// <summary>
    /// 편집 화면의 [완료]·ESC. 편집에서 나가 정지·잠금을 풀고, 조정한 사각형을 화면에 적용하되 저장하지 않고 미저장 뷰포트로 남긴다.
    /// 파일에 남기는 것은 설정 그래픽 탭의 [저장]이 한다(Figma "변경 즉시 실시간 동기화되어 보이다가 '저장' 버튼 누르면 최종 확정").
    /// 편집을 열어 둔 채 패널로 돌아가면 그동안 바탕화면 전체가 클릭을 받지 않으므로, 편집 자체는 여기서 끝낸다.
    /// </summary>
    public void EndEditKeepPreview()
    {
        if (!_isEditing)
            return;
        _pendingViewport = _previewViewport;
        _pendingRoomCenterX = _previewRoomCenterX;
        // 손댔다가 저장한 값으로 돌려 놓았으면 미저장이 아니다. 지금 적용된 값(_effectiveViewport)은 앞선 미저장 값일 수 있어
        // 그것과 비교하면, 다시 [조정]해 손대지 않고 [완료]할 때 앞서 손댄 것이 미저장으로 잡히지 않는다.
        // 방 가운데도 함께 본다 — 옮긴 뒤 변을 끌어 사각형만 원래대로 돌려 놓으면 방만 바뀌어 있다.
        // 방은 정수 거리만 더해지고 시작값은 x.5 단위라 float를 그대로 비교해도 된다.
        _hasPendingViewport =
            !_previewViewport.Equals(ClampToVisible(SavedViewport)) || _previewRoomCenterX != _roomCenterX;
        RefreshEffectiveViewport();
        ExitEdit();
    }

    /// <summary>
    /// 설정 그래픽 탭의 [저장]. 미저장 뷰포트가 있으면 확정해 저장한다 — 뷰포트를 확정하는 유일한 경로다.
    /// 그다음 지금 적용된 뷰포트로 <see cref="Committed"/>를 울린다. 줌만 바꿔 저장해도 울린다.
    /// </summary>
    public void Commit()
    {
        if (_hasPendingViewport)
        {
            // 방 가운데를 먼저 바꾼다 — 아래 신호를 듣는 저장 바인더·배경·장식이 RoomCenterX로 새 값을 읽는다.
            _viewport = _pendingViewport;
            _usesDefaultViewport = false;
            _roomCenterX = _pendingRoomCenterX;
            _hasPendingViewport = false;
            ViewportSaved?.Invoke(_viewport);
            RefreshEffectiveViewport();
            PublishViewportConfirmed();
        }
        Committed?.Invoke(_effectiveViewport);
    }

    /// <summary>
    /// 그래픽 탭의 미저장 변경을 버렸을 때 부른다(미저장 확인). 미저장 뷰포트가 있으면 저장한 뷰포트로 되돌려 <see cref="ViewportConfirmed"/>를 울린다.
    /// 그다음 미저장 뷰포트가 없어도 <see cref="Committed"/>를 울린다 — 미저장 동안 새로 드러난 곳(넓힌 뷰포트, 또는 줌을 낮춰 다시 보인 잘려 있던 부분)에 놓은 장식이
    /// 저장한 화면 밖에 남지 않게 회수하려는 것이다. 줌만 미저장이었으면 되돌린 줌은 SetZoom이 이미 적용했으므로 여기서는 신호만 울린다.
    /// 되돌린 화면도 사용자가 저장한 화면이므로 [저장](<see cref="Commit"/>)과 같은 모양이다. 회수 판정이 되돌린 줌으로 되도록, 크기 단계를 먼저 되돌린 뒤 부른다(settings.md).
    /// </summary>
    public void DiscardPendingViewport()
    {
        if (_hasPendingViewport)
        {
            _hasPendingViewport = false;
            RefreshEffectiveViewport();
            PublishViewportConfirmed();
        }
        Committed?.Invoke(_effectiveViewport);
    }

    // ===== 내부 =====

    private void ExitEdit()
    {
        _isEditing = false;
        if (_windowManager != null)
        {
            _windowManager.ReleaseClickThroughSuspend(this);
            _windowManager.ReleaseResizeSuspend(this);
        }
        WorldInputLock.Release(this);
        if (_relayoutAfterEdit)
        {
            _relayoutAfterEdit = false;
            Relayout();
        }
        else
        {
            PublishViewportConfirmed();
        }
        EditModeChanged?.Invoke(false);
    }

    /// <summary>창을 작업 영역에 놓고 카메라를 보이는 영역에 프레이밍한다.
    /// 부팅 시 1회와 ReadjustWindow에서만 부른다 — 뷰포트가 바뀌어도 창·카메라는 그대로다(줌은 카메라만 다시 맞춘다).</summary>
    private void ApplyScreenLayout()
    {
        RefreshBaseSpace();
        RefreshVisibleRect();

        if (_windowManager != null)
        {
            _windowManager.ApplyRegion(
                _baseSpaceScreenRect.x,
                _baseSpaceScreenRect.y,
                _baseSpaceScreenRect.width,
                _baseSpaceScreenRect.height
            );
            if (_verifyWindow != null)
                StopCoroutine(_verifyWindow);
            _verifyWindow = StartCoroutine(VerifyWindowRect());
        }
        FrameCamera();
    }

    // 배율(DPI)이 다른 모니터로 옮기면 Unity가 창 크기를 다시 잡을 수 있다(MultiMonitorPreparation.md §4, 미확인).
    // 확인을 기다리지 않고, 옮긴 뒤 몇 프레임 동안 창이 목표와 다르면 한 번 더 맞춘다. 옮길 때만 도는 비용이다.
    private IEnumerator VerifyWindowRect()
    {
        for (int i = 0; i < 3; i++)
        {
            yield return null;
            if (_windowManager.TryGetWindowRect(out RectInt actual) && !actual.Equals(_baseSpaceScreenRect))
            {
                _windowManager.ApplyRegion(
                    _baseSpaceScreenRect.x,
                    _baseSpaceScreenRect.y,
                    _baseSpaceScreenRect.width,
                    _baseSpaceScreenRect.height
                );
            }
        }
        _verifyWindow = null;
    }

    private void FrameCamera()
    {
        if (_cameraFitter != null)
            _cameraFitter.Frame(_visibleRect, _baseSpaceSize);
    }

    // 보이는 영역 = 베이스 공간을 오른쪽 아래 기준으로 1/zoom배 한 것. 오른쪽 아래 모서리(메뉴 바·지면)가 기준점이다.
    private void RefreshVisibleRect()
    {
        int w = Mathf.RoundToInt(_baseSpaceSize.x / _zoom);
        int h = Mathf.RoundToInt(_baseSpaceSize.y / _zoom);
        _visibleRect = new RectInt(_baseSpaceSize.x - w, 0, w, h);
    }

    // 화면 크기를 저장한 적이 없으면 보이는 영역 전체다. 줌을 줄여도 전체 화면으로 쓰던 사람의 왼쪽·위가 비지 않게 하려는 것이다.
    private RectInt SavedViewport => _usesDefaultViewport ? _visibleRect : _viewport;

    private void RefreshEffectiveViewport() =>
        _effectiveViewport = ClampToVisible(_hasPendingViewport ? _pendingViewport : SavedViewport);

    /// <summary>지금 적용된 뷰포트(미저장 값일 수 있다)를 알린다. 창·카메라는 건드리지 않는다 —
    /// 뷰포트는 렌더링이 아니라 게임플레이 규칙의 기준이기 때문이다.</summary>
    private void PublishViewportConfirmed() => ViewportConfirmed?.Invoke(_effectiveViewport);

    private void RefreshBaseSpace()
    {
        if (_hasTargetWorkArea)
        {
            _baseSpaceScreenRect = _targetWorkArea;
        }
        else if (_windowManager != null && _windowManager.TryGetWorkAreaRect(out RectInt workArea))
        {
            _baseSpaceScreenRect = workArea;
        }
        else
        {
            // Editor 등 Win32 불가 환경 — 현재 화면 크기를 작업 영역으로 간주(카메라 프레이밍은 검증 가능)
            _baseSpaceScreenRect = new RectInt(0, 0, Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1));
        }

        // 베이스 공간은 작업 영역을 마스터 캔버스 폭에 맞춰 늘인 것 — 폭 기준이라 작업표시줄 유무로
        // 배율이 흔들리지 않고, UI CanvasScaler(Match=Width)와 같은 배율이 된다. 높이는 종횡비를 따른다.
        _baseSpaceSize = new Vector2Int(
            MasterCanvasWidthPx,
            Mathf.RoundToInt(_baseSpaceScreenRect.height * (float)MasterCanvasWidthPx / _baseSpaceScreenRect.width)
        );
    }

    /// <summary>베이스 px 하나가 화면에서 몇 px인가 = 작업 영역 폭 / 마스터 캔버스 폭. 4K에서 1.
    /// UI CanvasScaler와 같은 배율이고, 줌은 곱하지 않는다. 바뀌는 때는 <see cref="ViewportConfirmed"/>가 울릴 때뿐이다.</summary>
    public float ScreenPxPerBasePx => _baseSpaceScreenRect.width / (float)MasterCanvasWidthPx;

    private RectInt WorkAreaPxToBasePx(RectInt r)
    {
        float s = ScreenPxPerBasePx;
        return new RectInt(
            Mathf.RoundToInt(r.x / s),
            Mathf.RoundToInt(r.y / s),
            Mathf.RoundToInt(r.width / s),
            Mathf.RoundToInt(r.height / s)
        );
    }

    // 보이는 영역 안으로 맞춘다. 크기를 먼저 줄이고 위치를 민다 — 줌을 키우면 왼쪽·위쪽이 잘려 오른쪽 아래로 모인다.
    private RectInt ClampToVisible(RectInt r)
    {
        RectInt v = _visibleRect;
        r.width = Mathf.Clamp(r.width, Mathf.Min(MinViewportSize.x, v.width), v.width);
        r.height = Mathf.Clamp(r.height, Mathf.Min(MinViewportSize.y, v.height), v.height);
        r.x = Mathf.Clamp(r.x, v.xMin, v.xMax - r.width);
        r.y = Mathf.Clamp(r.y, v.yMin, v.yMax - r.height);
        return r;
    }
}
