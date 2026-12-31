#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-2.0-or-later
"""Makes the font files of the program from the open source originals (SIL Open Font License).

    make_fonts.py SOURCE_DIR CJK_DIR OUT_DIR
SOURCE_DIR: BarlowCondensed and FiraSansCondensed (Regular, Bold), NotoSansArabic and JetBrainsMono from github.com/google/fonts.
CJK_DIR: NotoSansCJK-Regular.ttc and NotoSansCJK-Bold.ttc. Run it again after a change of the translations: the bold
Japanese, Korean and Chinese fonts hold the characters of the translations only."""
import os
import sys
from fontTools import subset
from fontTools.ttLib import TTCollection, TTFont
from fontTools.varLib import instancer

src, cjk, out = sys.argv[1:4]
os.makedirs(out, exist_ok=True)
find = lambda s: os.path.join(src, next(f for f in sorted(os.listdir(src)) if s in f and f.endswith('.ttf')))


def static(name, dest, chars, **axes):
    f = instancer.instantiateVariableFont(TTFont(find(name)), axes)
    save(f, dest, chars)


def save(f, dest, chars):
    o = subset.Options(layout_features=[], hinting=False, notdef_outline=True, name_IDs=[0, 1, 2, 13, 14], glyph_names=False)
    s = subset.Subsetter(o)
    s.populate(unicodes=chars)
    s.subset(f)
    f.save(os.path.join(out, dest))
    print(dest, os.path.getsize(os.path.join(out, dest)))


latin = [*range(0x20, 0x250), *range(0x2010, 0x2040), 0x20AC, 0x2122, 0x2190, 0x2191, 0x2192, 0x2193, 0x2212, 0x2260, 0x2264, 0x2265, 0xFFFD]
cyrillic = [*range(0x400, 0x530), 0x2116]
for w, n in (('Regular', 'ui'), ('Bold', 'ui_bold')):
    save(TTFont(find('BarlowCondensed-' + w)), n + '.ttf', latin)
    save(TTFont(find('FiraSansCondensed-' + w)), n + '_ru.ttf', cyrillic)
static('JetBrainsMono', 'mono.ttf', latin + cyrillic, wght=400)
arabic = [*range(0x20, 0x7F), *range(0x600, 0x700), *range(0xFE70, 0xFEFD), 0xFD3E, 0xFD3F]
static('NotoSansArabic', 'ar.ttf', arabic, wght=500, wdth=85)
static('NotoSansArabic', 'ar_bold.ttf', arabic, wght=700, wdth=85)


def two(codec, rows, cols):
    r = []
    for a in rows:
        for b in cols:
            try:
                r.append(ord(bytes([a, b]).decode(codec)))
            except (UnicodeDecodeError, TypeError):
                pass
    return r


hi = range(0xA1, 0xFF)
common = [*range(0x20, 0x7F), *range(0x3000, 0x3100), *range(0xFF01, 0xFF61), 0x2026, 0x00B7, 0x2019, 0x201C, 0x201D, 0x2192]
sets = {'JP': common + two('euc_jp', [*range(0xA1, 0xAA), *range(0xB0, 0xD0)], hi), 'KR': common + two('euc_kr', [0xA1, *range(0xB0, 0xC9)], hi), 'SC': common + two('gb2312', [0xA1, 0xA3, *range(0xB0, 0xD8)], hi)}
extra = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../src/Raxa/Assets/lang')
names = '日本語한국어中文'
for weight in ('Regular', 'Bold'):
    for f in TTCollection(os.path.join(cjk, 'NotoSansCJK-' + weight + '.ttc')).fonts:
        n = f['name'].getDebugName(1)
        for k, lang in (('JP', 'ja'), ('KR', 'ko'), ('SC', 'zh')):
            if n == 'Noto Sans CJK ' + k:
                p = os.path.join(extra, lang + '.json')
                own = [ord(c) for c in names + (open(p, encoding='utf-8').read() if os.path.exists(p) else '') if c >= ' ']
                save(f, lang + ('.otf' if weight == 'Regular' else '_bold.otf'), sorted(set(own + (sets[k] if weight == 'Regular' else [*range(0x20, 0x7F)]))))
