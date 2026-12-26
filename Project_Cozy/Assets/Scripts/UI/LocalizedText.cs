using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 같은 GameObject의 TMP 텍스트를 stringID의 현재 언어 문장과 그 언어의 대표 폰트로 채운다.
/// 하트 숫자처럼 언어와 무관하게 폰트를 유지할 텍스트에는 붙이지 않는다.
/// 프리팹에 고정된 문구(탭 이름, 버튼 글자 등)에 붙인다. 코드가 글자를 채우는 텍스트에는 붙이지 않는다 —
/// 그런 곳은 채우는 코드가 <see cref="LocalizationManager.Get"/>을 직접 부르고 언어 변경을 구독한다.
///
/// 패널은 CanvasGroup으로 숨기고 꺼지지 않으므로, 구독은 Start에서 걸어 파괴될 때까지 유지한다.
/// 탭 내용처럼 꺼진 채 시작하는 텍스트는 처음 켜질 때 Start가 돌며 현재 언어로 채워진다.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
[DisallowMultipleComponent]
public sealed class LocalizedText : MonoBehaviour
{
    [Tooltip("번역 표의 stringID. 예: UISettings.tab.general")]
    [SerializeField]
    private string _stringId;

    [Tooltip("테두리 견본 재질. 비우면 폰트의 기본 재질을 쓴다. 언어가 바뀌어 폰트가 달라져도 이 테두리를 이어받는다.")]
    [SerializeField]
    private Material _outlineStyle;

    [Tooltip("여러 줄이 될 때 줄 사이를 폰트 기본 간격의 몇 배로 할지. 1이면 건드리지 않는다.")]
    [Range(0.5f, 1f)]
    [SerializeField]
    private float _lineHeightRatio = 1f;

    // 폰트마다 글자 그림이 달라 재질을 함께 쓸 수 없다. 폰트와 견본 한 쌍에 하나만 만들어 나눠 쓴다.
    private static readonly Dictionary<(TMP_FontAsset font, Material style), Material> s_outlineMaterials = new();

    private TMP_Text _text;
    private LocalizationManager _localization;

    private void Awake() => _text = GetComponent<TMP_Text>();

    private void Start()
    {
        _localization = LocalizationManager.Instance;
        if (_localization == null)
        {
            Debug.LogWarning(
                $"[{nameof(LocalizedText)}] LocalizationManager 없음 — '{_stringId}'를 번역하지 못합니다.",
                this
            );
            return;
        }
        Refresh();
        _localization.LanguageChanged += Refresh;
    }

    private void OnDestroy()
    {
        if (_localization != null)
            _localization.LanguageChanged -= Refresh;
    }

    private void Refresh()
    {
        LocalizationManager.ApplyFont(_text);
        if (_outlineStyle != null)
            _text.fontSharedMaterial = OutlineMaterialFor(_text.font, _outlineStyle);
        if (_lineHeightRatio < 1f)
            _text.lineSpacing = LineSpacingFor(_text.font, _lineHeightRatio);
        _text.text = _localization.Get(_stringId);
    }

    // 폰트마다 기본 줄 간격이 크게 달라 고정값을 쓰면 어떤 언어는 겹치고 어떤 언어는 벌어진다.
    // lineSpacing의 단위는 글자 크기의 1/100이다.
    private static float LineSpacingFor(TMP_FontAsset font, float ratio)
    {
        var face = font.faceInfo;
        return (ratio - 1f) * 100f * face.scale * face.lineHeight / face.pointSize;
    }

    private static Material OutlineMaterialFor(TMP_FontAsset font, Material style)
    {
        if (style.GetTexture(ShaderUtilities.ID_MainTex) == font.atlasTexture)
            return style; // 견본이 이 폰트로 만든 재질이다

        if (s_outlineMaterials.TryGetValue((font, style), out Material material) && material != null)
            return material;

        material = new Material(font.material) { name = font.name + " - " + style.name };
        material.shaderKeywords = style.shaderKeywords;
        material.SetColor(ShaderUtilities.ID_OutlineColor, style.GetColor(ShaderUtilities.ID_OutlineColor));
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, style.GetFloat(ShaderUtilities.ID_OutlineWidth));
        material.SetFloat(ShaderUtilities.ID_FaceDilate, style.GetFloat(ShaderUtilities.ID_FaceDilate));
        s_outlineMaterials[(font, style)] = material;
        return material;
    }
}
