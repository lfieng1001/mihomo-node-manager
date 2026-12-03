# -*- coding: utf-8 -*-
"""给 War Thunder（Gaijin 系游戏）加直连规则。

HTTP 代理会劫持 launcher 的认证 HTTPS 流量、并且完全不接管游戏 UDP，
表现为启动器报 80130182「认证服务器不可用」。
这里把进程与 Gaijin 域名全部钉死为 DIRECT，同时改 config.yaml 与
gen_config.py 的 RULES_BLOCK，保证下次 rescan 重新生成配置时规则还在。
"""
import ast
import io
import shutil
import sys

ROOT = __file__.rsplit('\\', 1)[0].rsplit('\\', 1)[0]

GAME = (
    "  # 游戏/反作弊：一律直连（HTTP 代理会劫持认证与 UDP，导致 80130182）\n"
    "  - PROCESS-NAME,aces.exe,DIRECT\n"
    "  - PROCESS-NAME,launcher.exe,DIRECT\n"
    "  - DOMAIN-SUFFIX,gaijin.net,DIRECT\n"
    "  - DOMAIN-SUFFIX,gaijin.ru,DIRECT\n"
    "  - DOMAIN-SUFFIX,gaijin.com,DIRECT\n"
    "  - DOMAIN-SUFFIX,gjstg.com,DIRECT\n"
    "  - DOMAIN-KEYWORD,gaijin,DIRECT\n"
)

MARK = 'PROCESS-NAME,aces.exe'


def patch_gen_config():
    p = ROOT + r'\scripts\gen_config.py'
    s = io.open(p, encoding='utf-8').read()
    if MARK in s:
        print('gen_config: already patched')
        return
    old = "RULES_BLOCK = 'rules:\\n"
    if old not in s:
        raise SystemExit('gen_config anchor not found')
    escaped = GAME.replace('\\', '\\\\').replace("'", "\\'").replace('\n', '\\n')
    s = s.replace(old, "RULES_BLOCK = 'rules:\\n" + escaped, 1)
    shutil.copy(p, p + '.bak-game')
    io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
    ast.parse(io.open(p, encoding='utf-8').read())
    print('gen_config: patched + ast ok')


def patch_config():
    p = ROOT + r'\config.yaml'
    t = io.open(p, encoding='utf-8').read()
    if MARK in t:
        print('config: already patched')
        return
    i = t.find('\nrules:\n')
    if i < 0:
        raise SystemExit('config rules: not found')
    j = i + len('\nrules:\n')
    shutil.copy(p, p + '.bak-game')
    io.open(p, 'w', encoding='utf-8', newline='\n').write(t[:j] + GAME + t[j:])
    print('config: patched')


if __name__ == '__main__':
    patch_gen_config()
    patch_config()
    sys.exit(0)
