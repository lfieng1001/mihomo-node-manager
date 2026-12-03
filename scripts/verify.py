#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""逐节点验证真实可达性。

只测一个域名会被"延迟最低但其实隧不出 TLS/被目标站限流"的假节点骗到
（典型：某节点 chatgpt trace 通、github 直接 TLS 断），所以这里默认跑
两组目标，全部通过才算可用，并按总耗时升序写出 chatgpt_ok.json。

环境变量：
  VERIFY_URL    自定义主目标（默认 https://chatgpt.com/cdn-cgi/trace）
  VERIFY_EXTRA  自定义附加目标（逗号分隔，默认 https://github.com,https://www.google.com/generate_204）
  VERIFY_SKIP_EXTRA=1  只测主目标
"""
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
API = 'http://127.0.0.1:9090'

TRACE = os.environ.get('VERIFY_URL', 'https://chatgpt.com/cdn-cgi/trace')
CUSTOM = bool(os.environ.get('VERIFY_URL'))
_extras = os.environ.get(
    'VERIFY_EXTRA',
    'https://github.com,https://www.google.com/generate_204',
).split(',')
EXTRAS = [] if os.environ.get('VERIFY_SKIP_EXTRA') else [u.strip() for u in _extras if u.strip()]

LIMIT = int(sys.argv[1]) if len(sys.argv) > 1 else 30
UA = {'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)'}


def api_get(path, timeout=20):
    req = urllib.request.Request(API + path)
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode('utf-8', errors='ignore'))


def set_selected(group, name):
    url = f'{API}/proxies/{urllib.parse.quote(group, safe="")}'
    data = json.dumps({'name': name}).encode('utf-8')
    req = urllib.request.Request(url, data=data, method='PUT',
                                 headers={'Content-Type': 'application/json'})
    with urllib.request.urlopen(req, timeout=15) as r:
        r.read()


def opener_via_proxy():
    proxy = urllib.request.ProxyHandler({
        'http': 'http://127.0.0.1:7890',
        'https': 'http://127.0.0.1:7890',
    })
    return urllib.request.build_opener(proxy)


def fetch(opener, url, timeout=20):
    """返回 (status, body, elapsed_ms)"""
    t0 = time.time()
    req = urllib.request.Request(url, headers=UA)
    try:
        with opener.open(req, timeout=timeout) as r:
            body = r.read(8192).decode('utf-8', errors='ignore')
            return r.status, body, int((time.time() - t0) * 1000)
    except urllib.error.HTTPError as e:
        return e.code, '', int((time.time() - t0) * 1000)


def main():
    alive_path = os.path.join(ROOT, 'alive.json')
    if not os.path.exists(alive_path):
        print('[verify] alive.json missing', flush=True)
        sys.exit(1)
    with open(alive_path, 'r', encoding='utf-8') as f:
        alive = json.load(f)
    cand = alive[:LIMIT]
    print(f'[verify] testing {len(cand)} candidates, extra targets: {EXTRAS or "none"}', flush=True)

    ok = []
    for i, a in enumerate(cand, 1):
        name = a['name']
        try:
            set_selected('OPENAI', name)
            set_selected('PROXY', name)
            set_selected('AUTO', name)
            time.sleep(0.3)
            op = opener_via_proxy()

            status, body, cost = fetch(op, TRACE)
            loc = ''
            for line in body.splitlines():
                if line.startswith('loc='):
                    loc = line.split('=', 1)[1].strip()
            ok_status = (200 <= status < 400) if CUSTOM else (status == 200)
            if not loc and CUSTOM and ok_status:
                loc = 'OK'
            if not (ok_status and loc and loc.upper() != 'CN'):
                print(f'[bad] {i}/{len(cand)} status={status} loc={loc} {name}', flush=True)
                continue

            total = cost
            failed = None
            for url in EXTRAS:
                st, _b, c2 = fetch(op, url)
                total += c2
                if not (200 <= st < 400):
                    failed = f'{url} -> {st}'
                    break
            if failed:
                print(f'[bad] {i}/{len(cand)} {loc} {a.get("delay")}ms {name} | extra {failed}', flush=True)
                continue

            ok.append({'name': name, 'delay': a.get('delay'), 'loc': loc, 'score': total})
            print(f'[ok] {i}/{len(cand)} {loc} {a.get("delay")}ms {name} (score {total}ms)', flush=True)
        except Exception as e:
            print(f'[err] {i}/{len(cand)} {name} -> {e}', flush=True)

    ok.sort(key=lambda x: x.get('score') or x.get('delay') or 10 ** 9)
    with open(os.path.join(ROOT, 'chatgpt_ok.json'), 'w', encoding='utf-8') as f:
        json.dump(ok, f, ensure_ascii=False, indent=2)
    print(f'[verify] usable {len(ok)}', flush=True)
    if ok:
        print(f'[verify] best {ok[0]["name"]} (score {ok[0].get("score")}ms)', flush=True)


if __name__ == '__main__':
    main()
