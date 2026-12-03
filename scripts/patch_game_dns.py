# -*- coding: utf-8 -*-
"""给 Gaijin 域名加专用 DNS，避免 fallback-filter(geoip CN) 把解析丢给
1.1.1.1/8.8.8.8（国内不可达，表现为 dns resolve failed: couldn't find ip，
启动器随之报 80130182）。"""
import ast
import io
import shutil

ROOT = __file__.rsplit('\\', 1)[0].rsplit('\\', 1)[0]

POLICY = (
    "  nameserver-policy:\n"
    '    "+.gaijin.net":\n'
    "      - 223.5.5.5\n"
    "      - 119.29.29.29\n"
    '    "+.gaijin.ru":\n'
    "      - 223.5.5.5\n"
    "      - 119.29.29.29\n"
    '    "+.gaijin.com":\n'
    "      - 223.5.5.5\n"
    "      - 119.29.29.29\n"
    '    "+.gjstg.com":\n'
    "      - 223.5.5.5\n"
    "      - 119.29.29.29\n"
)

MARK = 'nameserver-policy'


def patch_config():
    p = ROOT + r'\config.yaml'
    t = io.open(p, encoding='utf-8').read()
    if MARK in t:
        print('config dns: already patched')
        return
    anchor = '  fallback:\n'
    i = t.find(anchor, t.find('\ndns:\n'))
    if i < 0:
        raise SystemExit('config dns fallback anchor not found')
    shutil.copy(p, p + '.bak-dns')
    io.open(p, 'w', encoding='utf-8', newline='\n').write(t[:i] + POLICY + t[i:])
    print('config dns: patched')


def patch_gen_config():
    p = ROOT + r'\scripts\gen_config.py'
    s = io.open(p, encoding='utf-8').read()
    if MARK in s:
        print('gen_config dns: already patched')
        return
    anchor = '  fallback:\\n'
    i = s.find(anchor, s.find('DNS_BLOCK'))
    if i < 0:
        raise SystemExit('gen_config DNS_BLOCK fallback anchor not found')
    escaped = POLICY.replace('\\', '\\\\').replace("'", "\\'").replace('\n', '\\n')
    shutil.copy(p, p + '.bak-dns')
    s = s[:i] + escaped + s[i:]
    io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
    ast.parse(io.open(p, encoding='utf-8').read())
    print('gen_config dns: patched + ast ok')


if __name__ == '__main__':
    patch_config()
    patch_gen_config()
