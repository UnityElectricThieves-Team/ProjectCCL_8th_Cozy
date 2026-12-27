using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// 번역 표 JSON(<c>LocalizedStrings.json</c>)을 읽어 문장과 글자 설정으로 들고 있는다. JSON의 모양을 아는 곳은 여기뿐이다.
/// Unity를 모르므로 로그를 남기지 않고, 잘못된 곳은 <see cref="Problems"/>에 담아 부른 쪽이 알리게 한다.
///
/// 잘못된 값은 그 값만 버리고 나머지는 계속 읽는다. 숫자 하나를 잘못 적었다고 모든 문장이 가짜 번역이 되지 않게 하기 위해서다.
/// </summary>
public sealed class LocalizationTable
{
    private readonly struct Cell
    {
        public readonly string Text;
        public readonly LocalizationTextStyle Style;

        public Cell(string text, LocalizationTextStyle style)
        {
            Text = text;
            Style = style;
        }
    }

    private readonly Dictionary<string, LocalizationFontStyle> _fonts = new();
    private readonly Dictionary<string, Dictionary<string, Cell>> _strings = new();
    private readonly List<string> _problems = new();

    /// <summary>읽으면서 버린 곳의 설명. 없으면 비어 있다.</summary>
    public IReadOnlyList<string> Problems => _problems;

    /// <summary>아무 문장도 없는 표. 표를 읽지 못했을 때 쓴다.</summary>
    public LocalizationTable() { }

    /// <param name="json">번역 표 전문. 문법이 깨졌으면 <see cref="JsonException"/>을 던진다.</param>
    public LocalizationTable(string json)
    {
        // 날짜처럼 생긴 문장이 날짜 값으로 바뀌지 않게 한다.
        using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
        var root = JObject.Load(reader);
        ReadFonts(root["fonts"] as JObject);
        ReadStrings(root["strings"] as JObject);
    }

    public IReadOnlyCollection<string> FontNames => _fonts.Keys;

    public bool TryGetFont(string fontName, out LocalizationFontStyle style) => _fonts.TryGetValue(fontName, out style);

    /// <summary>문장이 있으면 그 문장과 설정(없으면 null)을 돌려준다. 빈 문장은 없는 것으로 본다.</summary>
    public bool TryGetText(string id, string language, out string text, out LocalizationTextStyle style)
    {
        Cell cell = default;
        bool found = _strings.TryGetValue(id, out var row) && row.TryGetValue(language, out cell);
        text = cell.Text;
        style = cell.Style;
        return found && !string.IsNullOrEmpty(text);
    }

    private void ReadFonts(JObject fonts)
    {
        if (fonts == null)
        {
            _problems.Add("'fonts'가 없음 — 폰트 에셋에 저장된 값을 그대로 씁니다.");
            return;
        }
        foreach (var property in fonts.Properties())
        {
            var place = $"fonts/{property.Name}";
            if (property.Value is not JObject row)
            {
                _problems.Add($"{place}: 묶음이 아님");
                continue;
            }
            float? scale = null;
            float? characterSpacing = null;
            float? boldSpacing = null;
            float? lineHeight = null;
            foreach (var value in row.Properties())
            {
                switch (value.Name)
                {
                    case "scale":
                        scale = ReadPositive(value, place);
                        break;
                    case "characterSpacing":
                        characterSpacing = ReadNumber(value, place);
                        break;
                    case "boldSpacing":
                        boldSpacing = ReadNumber(value, place);
                        break;
                    case "lineHeight":
                        lineHeight = ReadPositive(value, place);
                        break;
                    default:
                        _problems.Add($"{place}: 모르는 이름 '{value.Name}'");
                        break;
                }
            }
            if (scale is { } s && characterSpacing is { } c && boldSpacing is { } b && lineHeight is { } l)
                _fonts[property.Name] = new LocalizationFontStyle(s, c, b, l);
            else
                _problems.Add($"{place}: 네 값이 모두 있어야 함 — 이 줄을 쓰지 않습니다.");
        }
    }

    private void ReadStrings(JObject strings)
    {
        if (strings == null)
        {
            _problems.Add("'strings'가 없음 — 모든 문장이 가짜 번역으로 표시됩니다.");
            return;
        }
        foreach (var property in strings.Properties())
        {
            if (property.Value is not JObject row)
            {
                _problems.Add($"{property.Name}: 묶음이 아님");
                continue;
            }
            var cells = new Dictionary<string, Cell>(row.Count);
            foreach (var cell in row.Properties())
            {
                var place = $"{property.Name}/{cell.Name}";
                if (cell.Value.Type == JTokenType.String)
                    cells[cell.Name] = new Cell((string)cell.Value, null);
                else if (cell.Value is JObject detail)
                    cells[cell.Name] = ReadCell(detail, place);
                else if (cell.Value.Type != JTokenType.Null)
                    _problems.Add($"{place}: 글자도 묶음도 아님");
            }
            _strings[property.Name] = cells;
        }
    }

    private Cell ReadCell(JObject detail, string place)
    {
        string text = null;
        var style = new LocalizationTextStyle();
        foreach (var value in detail.Properties())
        {
            switch (value.Name)
            {
                case "text":
                    text = ReadString(value, place);
                    break;
                case "scale":
                    style.Scale = ReadPositive(value, place);
                    break;
                case "characterSpacing":
                    style.CharacterSpacing = ReadNumber(value, place);
                    break;
                case "lineHeight":
                    style.LineHeight = ReadPositive(value, place);
                    break;
                case "font":
                    style.Font = ReadString(value, place);
                    if (style.Font != null && !_fonts.ContainsKey(style.Font))
                    {
                        _problems.Add($"{place}: 'fonts'에 없는 폰트 '{style.Font}'");
                        style.Font = null;
                    }
                    break;
                default:
                    _problems.Add($"{place}: 모르는 이름 '{value.Name}'");
                    break;
            }
        }
        return new Cell(text, style);
    }

    private float? ReadNumber(JProperty value, string place)
    {
        if (value.Value.Type is JTokenType.Integer or JTokenType.Float)
        {
            // decimal·BigInteger로 읽힌 큰 수도 예외 없이 거른다.
            var number = value.Value.ToObject<double>();
            if (number is > -10000 and < 10000)
                return (float)number;
        }
        _problems.Add($"{place}: '{value.Name}'의 값이 잘못됨({value.Value})");
        return null;
    }

    private float? ReadPositive(JProperty value, string place)
    {
        var number = ReadNumber(value, place);
        if (number is not <= 0f)
            return number;
        _problems.Add($"{place}: '{value.Name}'은 0보다 커야 함");
        return null;
    }

    private string ReadString(JProperty value, string place)
    {
        if (value.Value.Type == JTokenType.String)
            return (string)value.Value;
        _problems.Add($"{place}: '{value.Name}'이 글자가 아님");
        return null;
    }
}
