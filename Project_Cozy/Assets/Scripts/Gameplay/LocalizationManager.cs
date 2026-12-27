using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;

/// <summary>
/// 화면 문장의 번역 표를 들고, stringID로 현재 언어의 문장을 내준다.
/// 표는 JSON 하나이고(<see cref="LocalizationTable"/>), 시작할 때 한 번 읽어 전부 들고 있는다 —
/// 빈 칸을 기본 언어로 채우려면 어차피 여러 언어를 함께 들고 있어야 하고, 문장 수백 개 규모라 부담이 없다.
///
/// 글자의 크기·자간·행간도 같은 표가 정한다. 폰트마다 기본값이 있고, stringID에 적은 설정이 그 문장에서만 기본값을 대신한다.
/// 계산은 <see cref="LocalizationTextStyler"/>가 하고, 화면 코드는 이 클래스만 부른다.
///
/// 현재 언어 칸이 비면 en-US로, 그것도 비면 가짜 번역(ko-KR 문장을 괄호로 감싸 늘린 것)으로 대신한다.
/// 가짜 번역이 화면에 보이면 그 문장은 번역이 빠졌다는 뜻이다.
///
/// 언어는 <see cref="SettingsManager"/>가 소유하고, 이 매니저는 그걸 따라간다. 설정의 <c>Changed</c>는
/// 토글 하나만 바뀌어도 울리므로, 언어가 실제로 바뀐 때만 <see cref="LanguageChanged"/>로 다시 알린다.
///
/// 씬 단일 인스턴스(Singleton). 실행 순서 -90 — <see cref="SettingsManager"/>(-100)가 설정을 읽은 뒤에
/// 언어를 가져오고, 텍스트들의 Start보다 먼저 표를 준비한다.
/// </summary>
[DefaultExecutionOrder(-90)]
[DisallowMultipleComponent]
public sealed class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance { get; private set; }

    [Tooltip("번역 표 JSON(Assets/Localization/LocalizedStrings.json).")]
    [SerializeField]
    private TextAsset _table;

    [Header("언어별 대표 폰트 — 비워 두면 한국어 폰트를 쓴다")]
    [SerializeField]
    private TMP_FontAsset _koreanFont;

    [SerializeField]
    private TMP_FontAsset _englishFont;

    [SerializeField]
    private TMP_FontAsset _japaneseFont;

    [SerializeField]
    private TMP_FontAsset _chineseSimplifiedFont;

    [SerializeField]
    private TMP_FontAsset _chineseTraditionalFont;

    // 현재 언어 칸이 비었을 때 대신 쓰는 언어.
    private const string FallbackLanguage = LanguageCodes.English;

    // 가짜 번역의 재료. 번역을 요청하는 쪽(기획)이 채우는 원문 언어다.
    private const string SourceLanguage = LanguageCodes.Korean;

    // TMP 굵기 표에서 700(Bold)의 자리.
    private const int BoldWeightIndex = 7;

    private readonly LocalizationTextStyler _styler = new();
    private LocalizationTable _strings = new();
    private SettingsManager _settings;
    private string _language = FallbackLanguage;

    /// <summary>언어가 실제로 바뀌었을 때만 울린다. 텍스트들이 받아서 글자와 폰트를 다시 채운다.</summary>
    public event Action LanguageChanged;

    /// <summary>
    /// 현재 언어의 대표 폰트. 번역되는 텍스트는 글자와 함께 이 폰트로 바꾼다.
    /// 대표 폰트에 없는 글자는 TMP 전역 대체 폰트가 채운다.
    /// </summary>
    private TMP_FontAsset Font
    {
        get
        {
            var font = _language switch
            {
                LanguageCodes.English => _englishFont,
                LanguageCodes.Japanese => _japaneseFont,
                LanguageCodes.ChineseSimplified => _chineseSimplifiedFont,
                LanguageCodes.ChineseTraditional => _chineseTraditionalFont,
                _ => null,
            };
            return font != null ? font : _koreanFont;
        }
    }

    /// <summary>코드가 글자를 채울 때 쓰는 진입점. 매니저가 없는 씬에서도 멈추지 않게 stringID를 그대로 돌려준다.</summary>
    public static string Localize(string id) => Instance != null ? Instance.Get(id) : id;

    /// <summary><see cref="Localize(string)"/>에 <see cref="Format"/>처럼 이름 붙은 자리 채우기를 더한 것.</summary>
    public static string Localize(string id, params (string name, object value)[] args) =>
        Instance != null ? Instance.Format(id, args) : id;

    /// <summary>
    /// 코드가 키로 텍스트를 채울 때 쓰는 진입점. 글자와 함께 현재 언어의 대표 폰트와 그 stringID의 글자 설정도 넣는다.
    /// <c>.text = Localize(...)</c>로 글자만 넣으면 언어가 바뀌어도 폰트와 설정이 그대로 남는다.
    /// </summary>
    public static void SetText(TMP_Text text, string id) => SetText(text, id, lineGapRatio: 1f);

    /// <summary><see cref="SetText(TMP_Text, string)"/>에 줄 간격 조정을 더한 것.</summary>
    /// <param name="lineGapRatio">여러 줄일 때 줄 사이 전체 간격에 곱하는 비율. 1이면 그대로 둔다.</param>
    public static void SetText(TMP_Text text, string id, float lineGapRatio)
    {
        ApplyStyle(text, id, lineGapRatio);
        text.text = Localize(id);
    }

    /// <summary><see cref="SetText(TMP_Text, string)"/>에 이름 붙은 자리 채우기를 더한 것.</summary>
    public static void SetText(TMP_Text text, string id, params (string name, object value)[] args) =>
        SetTextStyledBy(text, id, styleId: id, args);

    /// <summary>
    /// 문장은 <paramref name="id"/>에서, 글자 설정은 <paramref name="styleId"/>에서 가져온다. 상품 이름이 "이름 x1" 틀에
    /// 끼워지는 것처럼, 틀이 바뀌어도 알맹이에 적은 설정을 지켜야 할 때 쓴다.
    /// <paramref name="styleId"/>에 설정이 없으면 <paramref name="id"/>의 설정을 쓴다.
    /// </summary>
    public static void SetTextStyledBy(
        TMP_Text text,
        string id,
        string styleId,
        params (string name, object value)[] args
    )
    {
        ApplyStyle(text, HasStyle(styleId) ? styleId : id, lineGapRatio: 1f);
        text.text = Localize(id, args);
    }

    /// <summary>
    /// stringID가 없는 글자(드롭다운 항목, 가격 등)를 따로 채우는 곳에서 쓴다. 폰트를 현재 언어의 대표 폰트로 바꾸고,
    /// 크기·자간·행간은 프리팹에 저장된 값으로 되돌린다 — 한 텍스트가 문구와 가격을 오갈 때 문구의 설정이 남지 않게.
    /// 그래서 크기나 행간을 코드로 직접 정한 텍스트에는 부르지 않는다.
    /// </summary>
    public static void ApplyFont(TMP_Text text)
    {
        if (Instance != null && text != null && Instance.Font != null)
            Instance._styler.Apply(text, Instance.Font, style: null, lineGapRatio: 1f);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        LoadTable();
        ApplyFontDefaults();

        _settings = SettingsManager.Instance;
        if (_settings == null)
        {
            Debug.LogWarning(
                $"[{nameof(LocalizationManager)}] SettingsManager 없음 — 기본 언어({FallbackLanguage})로만 표시합니다.",
                this
            );
            return;
        }
        _language = _settings.Language;
        _settings.Changed += OnSettingsChanged;
    }

    private void OnDestroy()
    {
        if (_settings != null)
            _settings.Changed -= OnSettingsChanged;
        if (Instance == this)
            Instance = null;
    }

    private static bool HasStyle(string id) => Instance != null && Instance.Find(id).style != null;

    private static void ApplyStyle(TMP_Text text, string id, float lineGapRatio)
    {
        if (Instance == null || text == null || Instance.Font == null)
            return;
        var style = Instance.Find(id).style;
        // 연결되지 않은 폰트 이름은 표를 읽을 때 이미 경고했다. 그 문장은 대표 폰트로 보여 준다.
        var font = Instance.FindFont(style?.Font);
        Instance._styler.Apply(text, font != null ? font : Instance.Font, style, lineGapRatio);
    }

    // 문장과 글자 설정을 함께 찾는다. 현재 언어 칸이 비면 en-US, 그것도 비면 가짜 번역으로 대신한다.
    // 설정은 현재 언어 칸의 문장을 보여 줄 때만 돌려준다 — 다른 언어의 폰트에 맞춘 값이라 여기서 쓰면 어긋난다.
    private (string text, LocalizationTextStyle style) Find(string id)
    {
        if (_strings.TryGetText(id, _language, out var text, out var style))
            return (text, style);
        if (_strings.TryGetText(id, FallbackLanguage, out text, out _))
            return (text, null);
        return (Pseudo(_strings.TryGetText(id, SourceLanguage, out text, out _) ? text : id), null);
    }

    private string Get(string id)
    {
#if UNITY_EDITOR
        if (
            !_strings.TryGetText(id, _language, out _, out _)
            && !_strings.TryGetText(id, FallbackLanguage, out _, out _)
        )
        {
            var missing = _language == FallbackLanguage ? _language : $"{_language}, {FallbackLanguage} 모두";
            Debug.LogWarning(
                $"[{nameof(LocalizationManager)}] 번역 없음: '{id}' ({missing} 빈 칸) — 가짜 번역으로 표시합니다.",
                this
            );
        }
#endif
        return Find(id).text;
    }

    // Get으로 찾은 문장의 {이름} 자리를 채운다. 화면을 다시 채울 때만 불리는 경로라 문자열 할당은 신경 쓰지 않는다.
    private string Format(string id, params (string name, object value)[] args)
    {
        var text = Get(id);
        foreach (var (name, value) in args)
            text = text.Replace("{" + name + "}", value?.ToString());
        return text;
    }

    private void OnSettingsChanged()
    {
        if (_settings.Language == _language)
            return;
        _language = _settings.Language;
        LanguageChanged?.Invoke();
    }

    private void LoadTable()
    {
        if (_table == null)
        {
            Debug.LogWarning(
                $"[{nameof(LocalizationManager)}] 번역 표가 비어 있음 — 모든 문장이 가짜 번역으로 표시됩니다.",
                this
            );
            return;
        }
        try
        {
            _strings = new LocalizationTable(_table.text);
        }
        catch (JsonException e)
        {
            Debug.LogError($"[{nameof(LocalizationManager)}] 번역 표를 읽지 못함: {e.Message}", this);
            return;
        }
        foreach (var problem in _strings.Problems)
            Warn(problem);
    }

    // 텍스트들이 처음 그려지기 전에 폰트 기본값을 넣는다.
    private void ApplyFontDefaults()
    {
        foreach (var font in StyledFonts())
        {
            if (_strings.TryGetFont(font.name, out var style))
                LocalizationTextStyler.ApplyDefaults(font, style);
            else
                Warn($"'fonts'에 '{font.name}' 줄이 없음 — 폰트 에셋에 저장된 값을 그대로 씁니다.");
        }
        foreach (var fontName in _strings.FontNames)
        {
            if (FindFont(fontName) == null)
                Warn($"'fonts'의 '{fontName}'은 언어별 폰트도 전역 대체 폰트도 아님 — 쓰이지 않습니다.");
        }
    }

    private TMP_FontAsset FindFont(string fontName)
    {
        if (fontName == null)
            return null;
        foreach (var font in StyledFonts())
        {
            if (font.name == fontName)
                return font;
        }
        return null;
    }

    // 'fonts' 기본값을 받는 폰트. 언어별 대표 폰트와 거기에 연결된 굵은 폰트, 그리고 TMP 전역 대체 폰트다.
    // 굵은 글자와 대표 폰트에 없는 글자는 각각 그 폰트로 그려지므로 기본값도 따로 필요하다.
    private IEnumerable<TMP_FontAsset> StyledFonts()
    {
        var seen = new HashSet<TMP_FontAsset>();
        foreach (
            var font in new[]
            {
                _koreanFont,
                _englishFont,
                _japaneseFont,
                _chineseSimplifiedFont,
                _chineseTraditionalFont,
            }
        )
        {
            if (font == null)
                continue;
            if (seen.Add(font))
                yield return font;
            var bold = font.fontWeightTable[BoldWeightIndex].regularTypeface;
            if (bold != null && seen.Add(bold))
                yield return bold;
        }
        if (TMP_Settings.fallbackFontAssets == null)
            yield break;
        foreach (var fallback in TMP_Settings.fallbackFontAssets)
        {
            if (fallback != null && seen.Add(fallback))
                yield return fallback;
        }
    }

    private void Warn(string message) => Debug.LogWarning($"[{nameof(LocalizationManager)}] 번역 표: {message}", this);

    // 괄호로 감싸고 약 40% 늘린다. 번역이 빠진 곳과, 긴 언어가 들어왔을 때 넘칠 UI가 함께 드러난다.
    private static string Pseudo(string text) => "[" + text + new string('~', Mathf.Max(1, text.Length * 2 / 5)) + "]";
}
