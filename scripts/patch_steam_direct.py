#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Steam 改直连：mihomo 规则 + DNS 策略 + Windows 系统代理绕过。

用法:
    python patch_steam_direct.py           # 只改文件（gen_config.py / config.yaml / sysproxy-on.ps1）
    python patch_steam_direct.py --apply   # 改完后再校验配置、热重载内核、刷新系统代理

幂等：已打过补丁的文件自动跳过；改动前自动备份 *.bak-steam。
之所以连 DNS 一起改：Steam 走直连时必须用国内 DNS 解析，否则拿到被污染/不属于本地的 CDN 地址。
"""
import ast
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GEN = ROOT / "scripts" / "gen_config.py"
CFG = ROOT / "config.yaml"
SYSPROXY = ROOT / "scripts" / "sysproxy-on.ps1"
CORE = ROOT / "core" / "bin" / "mihomo-windows-amd64-compatible.exe"
RELOAD = ROOT / "scripts" / "reload.py"
MARK = "# Steam：一律直连"

STEAM_PROCS = [
    "steam.exe", "steamwebhelper.exe", "steamservice.exe", "steamstart.exe",
    "gameoverlayui.exe", "gameoverlayui64.exe", "steamerrorreporter.exe",
    "steamerrorreporter64.exe", "streaming_client.exe", "steamcmd.exe",
]
STEAM_DOMAINS = [
    "steampowered.com", "steamcommunity.com", "steamstatic.com", "steamcontent.com",
    "steamserver.net", "steam-chat.com", "steamgames.com", "steamcdn-a.akamaihd.net",
    "steamuserimages-a.akamaihd.net", "steampw.com", "steamusercontent.com",
    "steamchina.com", "steamdeck.com", "valvesoftware.com", "valve.net",
]
DNS_SERVERS = ["223.5.5.5", "119.29.29.29"]


def rules_block(indent="  "):
    out = [indent + MARK + "（游戏平台/下载/社区，避免代理劫持认证与 UDP）"]
    for n in STEAM_PROCS:
        out.append(f"{indent}- PROCESS-NAME,{n},DIRECT")
    for d in STEAM_DOMAINS:
        out.append(f"{indent}- DOMAIN-SUFFIX,{d},DIRECT")
    return "\n".join(out)


def dns_block(indent="    "):
    out = []
    for d in STEAM_DOMAINS:
        out.append(f'{indent}"+.{d}":')
        for s in DNS_SERVERS:
            out.append(f"{indent}  - {s}")
    return "\n".join(out)


def backup(p):
    if not p.exists():
        return
    b = p.with_name(p.name + ".bak-steam")
    if not b.exists():
        shutil.copy2(p, b)


def patch_gen():
    src = GEN.read_text(encoding="utf-8")
    if MARK in src:
        print("[gen] already patched")
        return
    tree = ast.parse(src)
    nodes = {}
    for node in tree.body:
        if (isinstance(node, ast.Assign) and len(node.targets) == 1
                and isinstance(node.targets[0], ast.Name)
                and node.targets[0].id in ("DNS_BLOCK", "RULES_BLOCK")):
            nodes[node.targets[0].id] = node
    if set(nodes) != {"DNS_BLOCK", "RULES_BLOCK"}:
        raise SystemExit("[gen] DNS_BLOCK/RULES_BLOCK not found")
    rnode, dnode = nodes["RULES_BLOCK"], nodes["DNS_BLOCK"]
    rules = ast.literal_eval(rnode.value)
    dns = ast.literal_eval(dnode.value)
    if not rules.startswith("rules:\n"):
        raise SystemExit("[gen] unexpected RULES_BLOCK head")
    if "  nameserver-policy:\n" not in dns:
        raise SystemExit("[gen] nameserver-policy not found in DNS_BLOCK")
    rules = rules.replace("rules:\n", "rules:\n" + rules_block() + "\n", 1)
    dns = dns.replace("  nameserver-policy:\n", "  nameserver-policy:\n" + dns_block() + "\n", 1)
    lines = src.split("\n")
    lines[rnode.lineno - 1] = "RULES_BLOCK = " + repr(rules)
    lines[dnode.lineno - 1] = "DNS_BLOCK = " + repr(dns)
    new = "\n".join(lines)
    ast.parse(new)  # 语法自检
    backup(GEN)
    GEN.write_text(new, encoding="utf-8", newline="\n")
    print(f"[gen] patched RULES_BLOCK + {len(STEAM_PROCS) + len(STEAM_DOMAINS)} rules, "
          f"DNS_BLOCK + {len(STEAM_DOMAINS)} policy entries")


def patch_cfg():
    txt = CFG.read_text(encoding="utf-8")
    if MARK in txt:
        print("[cfg] already patched")
        return
    if "\nrules:\n" not in txt or "\n  nameserver-policy:\n" not in txt:
        raise SystemExit("[cfg] rules / nameserver-policy anchor not found")
    new = txt.replace("\nrules:\n", "\nrules:\n" + rules_block() + "\n", 1)
    new = new.replace("\n  nameserver-policy:\n", "\n  nameserver-policy:\n" + dns_block() + "\n", 1)
    assert MARK in new
    backup(CFG)
    CFG.write_text(new, encoding="utf-8", newline="")
    print("[cfg] patched config.yaml")


def patch_sysproxy(p=SYSPROXY):
    txt = p.read_text(encoding="utf-8-sig")
    if "steampowered.com" in txt:
        print(f"[sysproxy] already patched: {p}")
        return
    lines = txt.split("\n")
    hit = False
    for i, ln in enumerate(lines):
        if "ProxyOverride" not in ln:
            continue
        m = re.search(r"-Value '([^']*)'", ln)
        if not m:
            continue
        entries = m.group(1).split(";")
        for d in STEAM_DOMAINS:
            for e in (d, "*." + d):
                if e not in entries:
                    entries.append(e)
        lines[i] = ln[:m.start(1)] + ";".join(entries) + ln[m.end(1):]
        hit = True
        break
    if not hit:
        raise SystemExit(f"[sysproxy] ProxyOverride not found: {p}")
    backup(p)
    p.write_text("\n".join(lines), encoding="utf-8-sig", newline="")
    print(f"[sysproxy] patched ProxyOverride (+{len(STEAM_DOMAINS) * 2} bypass entries): {p}")


def run_apply():
    print("== mihomo -t ==")
    r = subprocess.run([str(CORE), "-d", str(ROOT), "-f", str(CFG), "-t"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120)
    tail = "\n".join((r.stdout + r.stderr).strip().splitlines()[-4:])
    print(tail)
    if r.returncode != 0 or "test is successful" not in (r.stdout + r.stderr):
        raise SystemExit("[apply] config test failed, nothing reloaded")
    env = {k: v for k, v in os.environ.items()
           if k.upper() not in ("HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY")}
    print("== reload ==")
    r = subprocess.run([sys.executable, str(RELOAD)], capture_output=True, text=True,
                       encoding="utf-8", errors="replace", env=env, timeout=60)
    print((r.stdout + r.stderr).strip())
    if r.returncode != 0:
        raise SystemExit("[apply] reload failed")
    print("== sysproxy-on.ps1 ==")
    exe = shutil.which("pwsh") or shutil.which("powershell")
    r = subprocess.run([exe, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(SYSPROXY)],
                       capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=60)
    print((r.stdout + r.stderr).strip())
    if r.returncode != 0:
        raise SystemExit("[apply] sysproxy-on failed")


def main():
    patch_gen()
    patch_cfg()
    patch_sysproxy(SYSPROXY)
    stage = ROOT / "installer" / "stage" / "scripts" / "sysproxy-on.ps1"
    if stage.exists():
        patch_sysproxy(stage)
    if "--apply" in sys.argv:
        run_apply()


if __name__ == "__main__":
    main()
