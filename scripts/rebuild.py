#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 alive_full.json 剔除 mihomo 拒绝的节点下标，重建 config.yaml。

用法: rebuild.py 582 611 ...
"""
import json, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_config as G

FULL = os.path.join(G.ROOT, 'alive_full.json')


def main():
    if not os.path.exists(FULL):
        print('[rebuild] alive_full.json missing')
        return 1
    with open(FULL, 'r', encoding='utf-8') as f:
        proxies = json.load(f)
    drop = set(int(x) for x in sys.argv[1:] if x.strip().isdigit())
    keep = [p for i, p in enumerate(proxies) if i not in drop]
    if not keep:
        print('[rebuild] nothing left')
        return 1
    with open(FULL, 'w', encoding='utf-8') as f:
        json.dump(keep, f, ensure_ascii=False)
    with open(G.OUT, 'w', encoding='utf-8') as f:
        f.write(G.build_yaml(keep))
    with open(os.path.join(G.ROOT, 'nodes.json'), 'w', encoding='utf-8') as f:
        json.dump([p['name'] for p in keep], f, ensure_ascii=False)
    print(f'[rebuild] dropped {sorted(drop)} kept {len(keep)} / {len(proxies)}')
    return 0


if __name__ == '__main__':
    sys.exit(main())