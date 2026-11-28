#!/usr/bin/env python3
# -*- coding: utf-8 -*-
import json, os, sys, time, urllib.request, urllib.error, concurrent.futures

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
API = 'http://127.0.0.1:9090'
TEST_URL = 'https://www.gstatic.com/generate_204'
TIMEOUT_MS = int(os.environ.get('PROBE_TIMEOUT', '6000'))

def api_get(path):
    req = urllib.request.Request(API + path)
    with urllib.request.urlopen(req, timeout=15) as r:
        return json.loads(r.read().decode('utf-8', errors='ignore'))

def delay_for(name):
    q = urllib.parse.quote(name, safe='')
    url = f'{API}/proxies/{q}/delay?timeout={TIMEOUT_MS}&url={urllib.parse.quote(TEST_URL, safe="")}' 
    try:
        req = urllib.request.Request(url)
        with urllib.request.urlopen(req, timeout=(TIMEOUT_MS/1000)+5) as r:
            obj = json.loads(r.read().decode('utf-8', errors='ignore'))
            d = obj.get('delay')
            if isinstance(d, (int,float)) and d > 0:
                return name, int(d)
    except Exception:
        pass
    return name, None

import urllib.parse

def main():
    try:
        proxies = api_get('/proxies')
    except Exception as e:
        print('[probe] api error', e, flush=True)
        sys.exit(1)
    allp = proxies.get('proxies', {})
    # collect actual proxy nodes (exclude groups)
    groups = {'DIRECT','REJECT','OPENAI','PROXY','AUTO','GLOBAL'}
    names = []
    for n, info in allp.items():
        if n in groups:
            continue
        t = (info or {}).get('type','')
        if t in ('Selector','URLTest','Fallback','LoadBalance','Relay'):
            continue
        names.append(n)
    print(f'[probe] testing {len(names)} nodes', flush=True)
    alive = []
    done = 0
    with concurrent.futures.ThreadPoolExecutor(max_workers=int(os.environ.get('PROBE_WORKERS', '40'))) as ex:
        futs = {ex.submit(delay_for, n): n for n in names}
        for fut in concurrent.futures.as_completed(futs):
            done += 1
            name, d = fut.result()
            if d is not None:
                alive.append({'name': name, 'delay': d})
            if done % 200 == 0:
                print(f'[probe] {done}/{len(names)} alive={len(alive)}', flush=True)
    alive.sort(key=lambda x: x['delay'])
    with open(os.path.join(ROOT, 'alive.json'), 'w', encoding='utf-8') as f:
        json.dump(alive, f, ensure_ascii=False, indent=2)
    print(f'[probe] alive {len(alive)} / {len(names)}', flush=True)
    for a in alive[:15]:
        print(f"  {a['delay']:>5}ms  {a['name']}", flush=True)

if __name__ == '__main__':
    main()