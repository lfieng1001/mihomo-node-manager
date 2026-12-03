#!/usr/bin/env python3
# -*- coding: utf-8 -*-
import json, os, sys, urllib.request, urllib.parse

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
API = 'http://127.0.0.1:9090'

def set_selected(group, name):
    url = f'{API}/proxies/{urllib.parse.quote(group, safe="")}'
    data = json.dumps({'name': name}).encode('utf-8')
    req = urllib.request.Request(url, data=data, method='PUT', headers={'Content-Type':'application/json'})
    with urllib.request.urlopen(req, timeout=15) as r:
        r.read()

def main():
    ok_path = os.path.join(ROOT, 'chatgpt_ok.json')
    if not os.path.exists(ok_path):
        print('[pick] chatgpt_ok.json missing', flush=True)
        sys.exit(1)
    with open(ok_path, 'r', encoding='utf-8') as f:
        ok = json.load(f)
    if not ok:
        print('[pick] no usable nodes', flush=True)
        sys.exit(2)
    ok.sort(key=lambda x: x.get('score') or x.get('delay') or 10 ** 9)
    name = ok[0]['name']
    for g in ('OPENAI','PROXY','AUTO'):
        try:
            set_selected(g, name)
        except Exception as e:
            print(f'[pick] warn set {g} failed: {e}', flush=True)
    print('[pick] selected', name, flush=True)

if __name__ == '__main__':
    main()