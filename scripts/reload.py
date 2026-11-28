#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""热重载 mihomo 配置：PUT /configs?force=true。成功返回 0。"""
import json, os, sys, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CFG = os.path.join(ROOT, 'config.yaml')

def main():
    body = json.dumps({'path': CFG}).encode('utf-8')
    req = urllib.request.Request(
        'http://127.0.0.1:9090/configs?force=true',
        data=body, method='PUT',
        headers={'Content-Type': 'application/json'})
    try:
        with urllib.request.urlopen(req, timeout=15) as r:
            print(f'[reload] http {r.status}')
        print('[reload] ok')
        return 0
    except Exception as e:
        print(f'[reload] failed: {e}')
        return 1

if __name__ == '__main__':
    sys.exit(main())