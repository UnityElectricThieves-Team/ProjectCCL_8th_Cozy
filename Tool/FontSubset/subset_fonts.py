"""일본어·중국어 폰트와 전역 대체 폰트에서 상용 글자와 게임이 쓰는 글자만 남긴 판을 만들고, 원본과 대조한다.

준비: pip install fonttools==4.69.1
사용: python -I subset_fonts.py <원본 폴더> <결과 폴더> <LocalizedStrings.json>

- 원본은 SOURCES의 주소에서 받아 한 폴더에 둔다. sha256이 다르면 멈춘다.
- 원본 폴더와 결과 폴더는 저장소 밖에 둔다. 결과 폴더는 새로 만들어지므로 미리 있으면 안 된다.
- 결과 파일만 Project_Cozy/Assets/Fonts/에 같은 이름으로 덮어쓴다. .meta는 그대로 둔다.
"""
import hashlib
import json
import os
import sys
from typing import NamedTuple, Optional

import fontTools
from fontTools import subset
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.ttLib import TTFont


class Source(NamedTuple):
    lang: str
    file: str
    url: str
    sha256: str
    output: str
    new_name: Optional[tuple] = None  # (패밀리, 스타일). None이면 원래 이름을 둔다.
    aliases: dict = {}  # {없는 글자: 대신 그릴 글자}
    keep_glyph_ids: bool = False  # 글자 번호를 원본 그대로 둘지


GOOGLE = "https://raw.githubusercontent.com/google/fonts/main/ofl/zenmarugothic/"
LXGW = "https://github.com/lxgw/975Yuan/releases/download/26.07.26/"
NOTO = "https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/OTF/Korean/"
GENSEN = "https://raw.githubusercontent.com/ButTaiwan/gensen-font/HEAD/otf/TW/"

# Zen Maru에는 전각 물결표(U+FF5E)가 없고, 모양이 같은 〜(U+301C)만 있다.
WAVE_DASH = {0xFF5E: 0x301C}

# 전역 대체 폰트. 어느 언어 화면에서든 쓰이므로 모든 언어의 글자를 남긴다.
FALLBACK = "fallback"

# LXGW는 라이선스(OFL의 예약 이름)상 고친 판에 원래 이름을 쓸 수 없어 이름을 바꾼다.
SOURCES = [
    Source("ja-JP", "ZenMaruGothic-Medium.ttf", GOOGLE + "ZenMaruGothic-Medium.ttf",
           "3cfdb98a13571ede17fcc769f5093a97c38b80a7b9b2ab754a26b4d822092b3b",
           "ZenMaruGothic-Medium.ttf", aliases=WAVE_DASH),
    Source("ja-JP", "ZenMaruGothic-Bold.ttf", GOOGLE + "ZenMaruGothic-Bold.ttf",
           "fe24426b9c8b5523a0146a8235c8674eccf0493af354a53ec895c3596d9eb745",
           "ZenMaruGothic-Bold.ttf", aliases=WAVE_DASH),
    Source("zh-Hans", "LXGW975YuanSC-400W.ttf", LXGW + "LXGW975YuanSC-400W.ttf",
           "d14f5a453a221525f0db4887412712cbc03a84d0dc44ce2d22d51d1c136ed9a1",
           "CozyYuanSC-Regular.ttf", new_name=("Cozy Yuan SC", "Regular")),
    Source("zh-Hans", "LXGW975YuanSC-700W.ttf", LXGW + "LXGW975YuanSC-700W.ttf",
           "f392de4cba941f3c44c7770cfed7ac3c658b46b7e3a4b2546fe155010109d403",
           "CozyYuanSC-Bold.ttf", new_name=("Cozy Yuan SC", "Bold")),
    Source("zh-Hant", "GenSenRounded2TW-M.otf", GENSEN + "GenSenRounded2TW-M.otf",
           "b8286a42c534d31ca136c377ab3a3add7cf63058c67de8fec78e784ab26ec077",
           "GenSenRounded2TW-M.otf"),
    Source("zh-Hant", "GenSenRounded2TW-B.otf", GENSEN + "GenSenRounded2TW-B.otf",
           "050f9ebf394faab3c0ba59092ae3e4b6686b349eadb3018d76d385c5829a1267",
           "GenSenRounded2TW-B.otf"),
    # 이미 만들어 둔 폰트 에셋이 글자 번호를 저장하고 있어, 번호가 바뀌면 에디터에서 다른 글자가 나온다.
    Source(FALLBACK, "NotoSansCJKkr-Regular.otf", NOTO + "NotoSansCJKkr-Regular.otf",
           "6bcb2a0703aa137e874fc2dffa85f6c21ba9a67fa329e81b8c801663af7e992a",
           "NotoSansCJKkr-Regular.otf", keep_glyph_ids=True),
]

# 설정의 언어 드롭다운에 적힌 이름. 번역 표가 아니라 UIPanel_Settings.prefab에 있고, 현재 언어의 폰트로 그려진다.
LANGUAGE_NAMES = "English 한국어 简体中文 繁體中文 日本語"

# 라틴 글자와 일반 문장 부호는 어느 언어에나 넣는다.
BASE = {*range(0x20, 0x7F), *range(0xA0, 0x100), *range(0x2010, 0x2028), *range(0x3000, 0x3020), 0x2030, 0x20AC, 0x2122}
KEPT_NAME_IDS = {0, 5, 13, 14}  # 저작권·버전·라이선스 표시


def double_byte_chars(codec, leads, trails):
    """두 바이트 문자 집합의 정해진 구간에 있는 글자들."""
    chars = set()
    for lead in leads:
        for trail in trails:
            try:
                text = bytes([lead, trail]).decode(codec)
            except UnicodeDecodeError:
                continue
            if len(text) == 1:
                chars.add(ord(text))
    return chars


COMMON = {
    # JIS 제1수준 한자 + 가나·기호
    "ja-JP": double_byte_chars("cp932", [*range(0x81, 0x85), *range(0x88, 0x99)], [*range(0x40, 0x7F), *range(0x80, 0xFD)]),
    # GB2312 1급 한자 + 기호
    "zh-Hans": double_byte_chars("gb2312", [*range(0xA1, 0xA4), *range(0xB0, 0xD8)], range(0xA1, 0xFF)),
    # Big5 상용 한자 + 기호
    "zh-Hant": double_byte_chars("cp950", range(0xA1, 0xC7), [*range(0x40, 0x7F), *range(0xA1, 0xFF)]),
}
# 위 세 언어의 글자 + KS X 1001의 한글과 기호
COMMON[FALLBACK] = set().union(*COMMON.values(), double_byte_chars("euc_kr", range(0xA1, 0xC9), range(0xA1, 0xFF)))


def game_chars(strings_path):
    """언어별로 게임 화면에 실제로 나오는 글자."""
    with open(strings_path, encoding="utf-8-sig") as f:
        rows = json.load(f)["strings"].values()
    used = {lang: {ord(c) for c in LANGUAGE_NAMES} for lang in COMMON}
    for row in rows:
        for lang, cell in row.items():
            text = cell if isinstance(cell, str) else (cell or {}).get("text", "")
            chars = {ord(c) for c in text if c >= " "}
            used[FALLBACK] |= chars
            if lang in used:
                used[lang] |= chars
    return used


def check_source(path, sha256):
    with open(path, "rb") as f:
        actual = hashlib.sha256(f.read()).hexdigest()
    if actual != sha256:
        sys.exit(f"원본이 다름: {path}\n  기대 {sha256}\n  실제 {actual}")


def rename(font, family, style):
    table = font["name"]
    table.names = [n for n in table.names if n.nameID in KEPT_NAME_IDS]
    full, postscript = f"{family} {style}", f"{family.replace(' ', '')}-{style}"
    for name_id, value in {1: family, 2: style, 3: postscript, 4: full, 6: postscript}.items():
        table.setName(value, name_id, 3, 1, 0x409)


def make_subset(source, source_path, output_path, wanted):
    options = subset.Options()
    options.layout_features = ["kern"]
    options.hinting = False
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.retain_gids = source.keep_glyph_ids
    font = subset.load_font(source_path, options)
    for table in font["cmap"].tables:
        if table.isUnicode():
            for missing, stand_in in source.aliases.items():
                if missing not in table.cmap and stand_in in table.cmap:
                    table.cmap[missing] = table.cmap[stand_in]
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=wanted)
    subsetter.subset(font)
    if source.new_name:
        rename(font, *source.new_name)
    subset.save_font(font, output_path, options)


def compare_with_source(source, source_path, output_path, wanted):
    """(줄이며 잃은 글자, 폭이나 모양이 달라진 글자)를 돌려준다."""
    before, after = TTFont(source_path), TTFont(output_path)
    cmap_before, cmap_after = before.getBestCmap(), after.getBestCmap()
    glyphs_before, glyphs_after = before.getGlyphSet(), after.getGlyphSet()

    def drawn(font, glyphs, name):
        pen = DecomposingRecordingPen(glyphs)
        glyphs[name].draw(pen)
        return font["hmtx"][name][0], pen.value

    lost = [c for c in wanted if c in cmap_before and c not in cmap_after]
    changed = [
        c for c, name in cmap_after.items()
        if drawn(after, glyphs_after, name)
        != drawn(before, glyphs_before, cmap_before.get(c) or cmap_before[source.aliases[c]])
    ]
    if source.keep_glyph_ids:
        changed += [c for c in cmap_after if after.getGlyphID(cmap_after[c]) != before.getGlyphID(cmap_before[c])]
    return lost, changed


def main():
    source_dir, output_dir, strings_path = sys.argv[1:4]
    sys.stdout.reconfigure(encoding="utf-8")
    print("fontTools", fontTools.version)
    used = game_chars(strings_path)
    for source in SOURCES:
        check_source(os.path.join(source_dir, source.file), source.sha256)
    os.makedirs(output_dir)

    total = 0
    for source in SOURCES:
        source_path = os.path.join(source_dir, source.file)
        output_path = os.path.join(output_dir, source.output)
        wanted = COMMON[source.lang] | BASE | used[source.lang]
        make_subset(source, source_path, output_path, wanted)
        lost, changed = compare_with_source(source, source_path, output_path, wanted)
        result = TTFont(output_path)
        cmap = result.getBestCmap()
        absent = "".join(chr(c) for c in sorted(used[source.lang]) if c not in cmap)
        size = os.path.getsize(output_path)
        total += size
        print(f"{source.output}: {size / 1e6:.2f}MB, {len(cmap)}자, 잃음 {len(lost)}, 달라짐 {len(changed)}, "
              f"게임 글자 중 없음 [{absent}], 이름 {result['name'].getDebugName(4)}")
    print(f"합계 {total / 1e6:.2f}MB")


if __name__ == "__main__":
    main()
