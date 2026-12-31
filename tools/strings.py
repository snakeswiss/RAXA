#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-2.0-or-later
"""Lists the texts of the program and what each language file still lacks.

    strings.py            report
    strings.py --missing fr > todo.json"""
import glob
import json
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src')
CALL = re.compile(r'(?:\bL|\bT|MapError|GeomException)\(\s*("(?:[^"\\]|\\.)*")')
EXTRA = re.compile(r'//\s*text:\s*("(?:[^"\\]|\\.)*")')


def texts():
    out = {}
    for f in sorted(glob.glob(os.path.join(ROOT, '**', '*.cs'), recursive=True)):
        if os.sep + 'obj' + os.sep in f or os.sep + 'bin' + os.sep in f:
            continue
        s = open(f, encoding='utf-8').read()
        for r in (CALL, EXTRA):
            for m in r.finditer(s):
                out.setdefault(json.loads(m.group(1)), os.path.basename(f))
    return out


if __name__ == '__main__':
    all_ = texts()
    langs = sorted(glob.glob(os.path.join(ROOT, 'Raxa', 'Assets', 'lang', '*.json')))
    if len(sys.argv) > 2 and sys.argv[1] == '--missing':
        p = os.path.join(ROOT, 'Raxa', 'Assets', 'lang', sys.argv[2] + '.json')
        have = json.load(open(p, encoding='utf-8')) if os.path.exists(p) else {}
        json.dump({k: '' for k in all_ if k not in have}, sys.stdout, ensure_ascii=False, indent=0)
        sys.exit()
    print(len(all_), 'texts')
    for p in langs:
        have = json.load(open(p, encoding='utf-8'))
        lack = [k for k in all_ if k not in have]
        old = [k for k in have if k not in all_]
        bad = [k for k, v in have.items() if sorted(re.findall(r'\{\d\}', k)) != sorted(re.findall(r'\{\d\}', v))]
        print(os.path.basename(p), len(have), 'missing', len(lack), 'unused', len(old), 'placeholders', len(bad))
        for k in lack[:5]:
            print('   -', k)
        for k in bad[:5]:
            print('   !', k)
