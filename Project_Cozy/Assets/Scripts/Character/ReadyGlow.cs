using UnityEngine;

/// <summary>
/// 소녀로 변신할 수 있는 동물 뒤에서 깜박이는 노란 빛 테두리. 구름의 활성 표시(<see cref="CloudVisual"/>)와 같은 방식으로,
/// 지금 보이는 그림을 조금 키워 뒤에 한 색으로 그리고 알파만 오르내린다. 새 그림이 필요 없고, 애니메이션 프레임이 바뀌어도 따라간다.
///
/// Visual의 자식에 붙는다. 언제 보일지는 정하지 않고 <see cref="BaseCharacterController.ShowsReadyGlow"/>에 묻는다.
/// 고양이 그림은 흰색이 아니라 SpriteRenderer의 색(곱하기)으로는 노랗게 되지 않아서, 색을 덧입히는 셰이더(Cozy/SpriteTintOverlay) 재질을 쓴다.
/// 색은 재질에, 배율과 깜박이는 수치는 이 컴포넌트에 둔다. 연출 값이라 GameBalance에 두지 않는다(.claude/rules/unity/interaction-hit.md).
/// 콜라이더를 달지 않는다 — 판정은 Visual 그림 하나에서 가져온다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ReadyGlow : MonoBehaviour
{
    [Tooltip("따라 그릴 캐릭터 그림(부모 Visual).")]
    [SerializeField]
    private SpriteRenderer _source;

    [SerializeField]
    private BaseCharacterController _owner;

    [Tooltip("캐릭터 그림보다 얼마나 크게 그릴지. 커진 만큼이 테두리로 보인다.")]
    [SerializeField, Min(1f)]
    private float _sizeRatio = 1.08f;

    [Tooltip("한 번 밝아졌다 돌아오는 데 걸리는 시간(초).")]
    [SerializeField, Min(0.1f)]
    private float _periodSeconds = 1.2f;

    [Tooltip("가장 밝을 때 빛 테두리의 알파.")]
    [SerializeField, Range(0f, 1f)]
    private float _peakAlpha = 0.8f;

    private SpriteRenderer _renderer;
    private float _time;

    private void Awake()
    {
        _renderer = GetComponent<SpriteRenderer>();
        Hide();
    }

    // Animator가 프레임을 바꾼 뒤에 따라 그린다.
    [Roslyn.Utilities.PerformanceSensitive("per-frame")]
    private void LateUpdate()
    {
        if (!_owner.ShowsReadyGlow)
        {
            if (_renderer.enabled)
                Hide();
            return;
        }

        if (!_renderer.enabled)
        {
            _renderer.enabled = true;
            _time = 0f;
        }
        _renderer.sprite = _source.sprite;
        Place(_source.sprite, _source.flipX);
        // 순서를 따로 적어 두지 않는다. 캐릭터마다 순서가 달라서, 늘 자기 그림 바로 뒤에 오게 맞춘다.
        _renderer.sortingOrder = _source.sortingOrder - 1;

        _time = Mathf.Repeat(_time + Time.deltaTime, _periodSeconds);
        float wave = (1f - Mathf.Cos(_time / _periodSeconds * 2f * Mathf.PI)) * 0.5f;
        _renderer.color = new Color(1f, 1f, 1f, wave * _peakAlpha);
    }

    // 좌우 반전은 flipX가 아니라 가로 배율의 부호로 한다. 덧입히는 셰이더가 flipX를 반영하지 않아, 그대로 두면 왼쪽을 볼 때 테두리만 반대로 나온다.
    // 피벗은 발 근처라 피벗 기준으로 키우면 위로만 커진다. 그림 가운데가 겹치게 옮겨 사방으로 고르게 드러나게 한다.
    private void Place(Sprite sprite, bool flipped)
    {
        if (sprite == null)
            return;
        Vector3 center = sprite.bounds.center;
        if (flipped)
            center.x = -center.x;
        transform.localPosition = center * (1f - _sizeRatio);
        transform.localScale = new Vector3(flipped ? -_sizeRatio : _sizeRatio, _sizeRatio, 1f);
    }

    // 그림도 비운다. 들고 있으면 안 쓰는 그림이 메모리에서 내려가지 않는다.
    private void Hide()
    {
        _renderer.enabled = false;
        _renderer.sprite = null;
    }
}
