using System.Runtime.CompilerServices;
using TMPro;

/// <summary>
/// 글자의 크기·자간·행간을 계산해 넣는다. 이 계산을 하는 곳은 여기뿐이다. JSON·언어·stringID는 모른다.
///
/// 폰트 기본값은 텍스트가 아니라 폰트 에셋에 넣는다. 그래야 대체 폰트로 그려진 글자와, 번역을 거치지 않는
/// 숫자·가격에도 똑같이 적용된다. stringID에 적은 설정은 기본값과의 차이만큼 텍스트에서 옮긴다.
/// </summary>
public sealed class LocalizationTextStyler
{
    // 프리팹에 저장된 값. 설정은 늘 여기서 다시 계산해서, 앞 문장의 설정이 남거나 쌓이지 않는다.
    private sealed class Original
    {
        public float FontSize;
        public float FontSizeMin;
        public float FontSizeMax;
        public float CharacterSpacing;
        public float LineSpacing;
    }

    // 텍스트가 사라지면 기록도 함께 사라진다 — 만들었다 지우는 상점·도감 칸이 쌓이지 않는다.
    private readonly ConditionalWeakTable<TMP_Text, Original> _originals = new();

    /// <summary>폰트 에셋에 기본값을 넣는다. 글자를 처음 그리기 전에 한 번 부른다.</summary>
    public static void ApplyDefaults(TMP_FontAsset font, LocalizationFontStyle style)
    {
        var face = font.faceInfo;
        face.scale = style.Scale;
        face.lineHeight = style.LineHeight * face.pointSize;
        font.faceInfo = face;
        font.normalSpacingOffset = style.CharacterSpacing;
        font.boldSpacing = style.BoldSpacing;
    }

    /// <summary>
    /// 텍스트의 폰트와 크기·자간·행간을 정한다. <paramref name="style"/>이 null이면 프리팹 값으로 되돌린다.
    /// 폰트가 이미 같으면 넣지 않는다 — 같은 것을 넣어도 TMP가 메시를 다시 만든다.
    /// </summary>
    /// <param name="lineGapRatio">
    /// 줄 사이 전체 간격(폰트 기본 간격 + 행간)에 곱하는 비율. 폰트마다 기본 간격이 크게 달라, 고정값으로 줄이면
    /// 어떤 언어는 겹치고 어떤 언어는 벌어진다.
    /// </param>
    public void Apply(TMP_Text text, TMP_FontAsset font, LocalizationTextStyle style, float lineGapRatio)
    {
        var original = _originals.GetValue(text, Remember);
        if (text.font != font)
            text.font = font;

        float fontScale = font.faceInfo.scale;
        float sizeRatio = style?.Scale is { } scale ? scale / fontScale : 1f;
        if (text.enableAutoSizing)
        {
            // 자동 크기 조절은 최소·최대 사이에서 크기를 고르므로 그 두 값을 옮긴다.
            text.fontSizeMin = original.FontSizeMin * sizeRatio;
            text.fontSizeMax = original.FontSizeMax * sizeRatio;
        }
        else
        {
            text.fontSize = original.FontSize * sizeRatio;
        }

        float characterOffset = style?.CharacterSpacing is { } spacing ? spacing - font.normalSpacingOffset : 0f;
        text.characterSpacing = original.CharacterSpacing + characterOffset;

        // TMP는 폰트의 기본 줄 간격에 lineSpacing을 더한다. 둘을 같은 단위(글자 크기의 1/100)로 맞춰 계산한다.
        var face = font.faceInfo;
        float defaultGap = 100f * fontScale * face.lineHeight / face.pointSize;
        float gap = style?.LineHeight is { } lineHeight ? 100f * fontScale * lineHeight : defaultGap;
        text.lineSpacing = lineGapRatio * (gap + original.LineSpacing) - defaultGap;
    }

    private static Original Remember(TMP_Text text) =>
        new()
        {
            FontSize = text.fontSize,
            FontSizeMin = text.fontSizeMin,
            FontSizeMax = text.fontSizeMax,
            CharacterSpacing = text.characterSpacing,
            LineSpacing = text.lineSpacing,
        };
}
