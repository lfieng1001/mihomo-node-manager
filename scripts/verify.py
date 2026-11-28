#!/usr/bin/env python3
# -*- coding: utf-8 -*-
import json, os, sys, urllib.request, urllib.parse, urllib.error, time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
API = 'http://127.0.0.1:9090'
TRACE = os.environ.get('VERIFY_URL', 'https://chatgpt.com/cdn-cgi/trace')
LIMIT = int(sys.argv[1]) if len(sys.argv) > 1 else 30

def api_get(path, timeout=20):
    req = urllib.request.Request(API + path)
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode('utf-8', errors='ignore'))

def set_selected(group, name):
    url = f'{API}/proxies/{urllib.parse.quote(group, safe="")}'
    data = json.dumps({'name': name}).encode('utf-8')
    req = urllib.request.Request(url, data=data, method='PUT', headers={'Content-Type':'application/json'})
    with urllib.request.urlopen(req, timeout=15) as r:
        r.read()

def check_via_proxy():
    # use local mixed port as http proxy
    proxy = urllib.request.ProxyHandler({'http':'http://127.0.0.1:7890','https':'http://127.0.0.1:7890'})
    opener = urllib.request.build_opener(proxy)
    req = urllib.request.Request(TRACE, headers={'User-Agent':'Mozilla/5.0'})
    with opener.open(req, timeout=20) as r:
        body = r.read().decode('utf-8', errors='ignore')
        return r.status, body

def main():
    alive_path = os.path.join(ROOT, 'alive.json')
    if not os.path.exists(alive_path):
        print('[verify] alive.json missing', flush=True)
        sys.exit(1)
    with open(alive_path, 'r', encoding='utf-8') as f:
        alive = json.load(f)
    cand = alive[:LIMIT]
    print(f'[verify] testing {len(cand)} candidates', flush=True)
    ok = []
    for i, a in enumerate(cand, 1):
        name = a['name']
        try:
            set_selected('OPENAI', name)
            set_selected('PROXY', name)
            set_selected('AUTO', name)
            time.sleep(0.3)
            status, body = check_via_proxy()
            loc = ''
            for line in body.splitlines():
                if line.startswith('loc='):
                    loc = line.split('=',1)[1].strip()
            custom = bool(os.environ.get('VERIFY_URL'))
            ok_status = (200 <= status < 400) if custom else (status == 200)
            if not loc and custom and ok_status:
                loc = 'OK'
            if ok_status and loc and loc.upper() != 'CN':
                ok.append({'name': name, 'delay': a.get('delay'), 'loc': loc})
                print(f'[ok] {i}/{len(cand)} {loc} {a.get("delay")}ms {name}', flush=True)
            else:
                print(f'[bad] {i}/{len(cand)} status={status} loc={loc} {name}', flush=True)
        except Exception as e:
            print(f'[err] {i}/{len(cand)} {name} -> {e}', flush=True)
    with open(os.path.join(ROOT, 'chatgpt_ok.json'), 'w', encoding='utf-8') as f:
        json.dump(ok, f, ensure_ascii=False, indent=2)
    print(f'[verify] usable {len(ok)}', flush=True)

if __name__ == '__main__':
    main()