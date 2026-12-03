# -*- coding: utf-8 -*-
"""补充 warthunder.com 直连 + 专用 DNS。"""
import ast
import io
import shutil

ROOT = __file__.rsplit('\\', 1)[0].rsplit('\\', 1)[0]

RULE_OLD = '  - DOMAIN-SUFFIX,gaijin.com,DIRECT'
RULE_NEW = RULE_OLD + '\n  - DOMAIN-SUFFIX,warthunder.com,DIRECT'

DNS_OLD = '    "+.gjstg.com":\n      - 223.5.5.5\n      - 119.29.29.29\n'
DNS_NEW = DNS_OLD + '    "+.warthunder.com":\n      - 223.5.5.5\n      - 119.29.29.29\n'


def patch_config():
    p = ROOT + r'\config.yaml'
    t = io.open(p, encoding='utf-8').read()
    changed = False
    if 'warthunder.com,DIRECT' not in t:
        t = t.replace(RULE_OLD, RULE_NEW, 1)
        changed = True
    if '"+.warthunder.com"' not in t:
        t = t.replace(DNS_OLD, DNS_NEW, 1)
        changed = True
    if changed:
        shutil.copy(p, p + '.bak-wt')
        io.open(p, 'w', encoding='utf-8', newline='\n').write(t)
        print('config: patched')
    else:
        print('config: already ok')


def patch_gen_config():
    p = ROOT + r'\scripts\gen_config.py'
    s = io.open(p, encoding='utf-8').read()
    changed = False
    if 'warthunder.com,DIRECT' not in s:
        s = s.replace(RULE_OLD.replace('\n', '\\n'), RULE_NEW.replace('\n', '\\n'), 1)
        changed = True
    if 'warthunder.com\\"' not in s and '"+.warthunder.com"' not in s:
        s = s.replace(DNS_OLD.replace('\n', '\\n'), DNS_NEW.replace('\n', '\\n'), 1)
        changed = True
    if changed:
        shutil.copy(p, p + '.bak-wt')
        io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
        ast.parse(io.open(p, encoding='utf-8').read())
        print('gen_config: patched + ast ok')
    else:
        print('gen_config: already ok')


if __name__ == '__main__':
    patch_config()
    patch_gen_config()
