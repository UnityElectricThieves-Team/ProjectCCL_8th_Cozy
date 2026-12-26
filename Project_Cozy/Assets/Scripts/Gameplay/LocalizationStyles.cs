/// <summary>
/// 폰트 하나의 글자 기본값. 번역 표의 <c>fonts</c> 한 줄이다. 네 값이 모두 있다.
/// </summary>
public readonly struct LocalizationFontStyle
{
    /// <summary>프리팹에 적힌 글자 크기에 곱하는 배율.</summary>
    public readonly float Scale;

    /// <summary>자간. 글자 크기의 1/100 단위.</summary>
    public readonly float CharacterSpacing;

    /// <summary>굵은 글자에 더해지는 자간. 단위는 자간과 같다.</summary>
    public readonly float BoldSpacing;

    /// <summary>줄 간격. 그려지는 글자 크기의 몇 배인지.</summary>
    public readonly float LineHeight;

    public LocalizationFontStyle(float scale, float characterSpacing, float boldSpacing, float lineHeight)
    {
        Scale = scale;
        CharacterSpacing = characterSpacing;
        BoldSpacing = boldSpacing;
        LineHeight = lineHeight;
    }
}

/// <summary>
/// stringID의 언어 칸 하나에 적은 글자 설정. 적지 않은 값은 null이고, 그 값은 폰트 기본값을 따른다.
/// 값의 뜻은 <see cref="LocalizationFontStyle"/>과 같다.
/// </summary>
public sealed class LocalizationTextStyle
{
    /// <summary>이 문장만 쓸 폰트의 이름(번역 표의 <c>fonts</c>에 있는 이름).</summary>
    public string Font;

    public float? Scale;
    public float? CharacterSpacing;
    public float? LineHeight;
}
