#!/usr/bin/env python3
# -*- coding: utf-8 -*-
import json, os, sys, re, socket, concurrent.futures, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from v2parse import parse_text

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SUBS = os.path.join(ROOT, 'subs')
OUT = os.path.join(ROOT, 'config.yaml')
MAX_CANDIDATES = 2500

GOOD = ['美国','US','United States','日本','JP','Japan','新加坡','SG','Singapore','台湾','TW','Taiwan','韩国','KR','Korea','德国','DE','Germany','英国','UK','GB','France','FR','荷兰','NL','加拿大','CA','AE','法国','意大利','IT','Italy','西班牙','ES','Spain','瑞士','CH','Switzerland','瑞典','SE','Sweden','挪威','NO','Norway','芬兰','FI','Finland','丹麦','DK','Denmark','波兰','PL','Poland','捷克','CZ','Czech','奥地利','AT','Austria','比利时','BE','Belgium','爱尔兰','IE','Ireland','葡萄牙','PT','Portugal','希腊','GR','Greece','罗马尼亚','RO','Romania','保加利亚','BG','Bulgaria','克罗地亚','HR','Croatia','斯洛文尼亚','SI','Slovenia','斯洛伐克','SK','Slovakia','匈牙利','HU','Hungary','立陶宛','LT','Lithuania','拉脱维亚','LV','Latvia','爱沙尼亚','EE','Estonia','乌克兰','UA','Ukraine','阿塞拜疆','AZ','Azerbaijan','哈萨克斯坦','KZ','Kazakhstan','土耳其','TR','Turkey','以色列','IL','Israel','阿联酋','AE','UAE','沙特','SA','Saudi Arabia','卡塔尔','QA','Qatar','巴林','BH','Bahrain','阿曼','OM','Oman','科威特','KW','Kuwait']
BAD = ['中国','China','CN-','CN ','香港','HK','Hong Kong','俄罗斯','RU-','RU ','Russia','伊朗','IR-','IR ','Iran']

AMERICAS = ['美国','US','United States','Canada','加拿大','CA','Brazil','巴西','BR','Mexico','墨西哥','MX','Argentina','阿根廷','AR','Chile','智利','CL','Colombia','哥伦比亚','CO','Peru','秘鲁','PE','Uruguay','乌拉圭','UY','Ecuador','厄瓜多尔','EC','Venezuela','委内瑞拉','VE','Panama','巴拿马','PA','哥斯达黎加','Costa Rica','CR','美洲','America']
EUROPE = ['德国','Germany','DE','英国','United Kingdom','UK','GB','France','法国','FR','荷兰','Netherlands','NL','意大利','IT','Italy','西班牙','ES','Spain','瑞士','CH','Switzerland','瑞典','SE','Sweden','挪威','NO','Norway','芬兰','FI','Finland','丹麦','DK','Denmark','波兰','PL','Poland','捷克','CZ','Czech','奥地利','AT','Austria','比利时','BE','Belgium','爱尔兰','IE','Ireland','葡萄牙','PT','Portugal','希腊','GR','Greece','罗马尼亚','RO','Romania','保加利亚','BG','Bulgaria','克罗地亚','HR','Croatia','斯洛文尼亚','SI','Slovenia','斯洛伐克','SK','Slovakia','匈牙利','HU','Hungary','立陶宛','LT','Lithuania','拉脱维亚','LV','Latvia','爱沙尼亚','EE','Estonia','乌克兰','UA','Ukraine','欧洲','Europe','土耳其','TR','Turkey','塞尔维亚','RS','Serbia','卢森堡','LU','Luxembourg','冰岛','IS','Iceland','摩尔多瓦','MD','Moldova']

# 亚洲池：优先日本/新加坡/台湾/韩国（低延迟且 ChatGPT 不拦），
# 香港不入池——它和大陆出口一样会被 OpenAI 直接拒绝（见 BAD）。
ASIA = ['日本','JP','Japan','东京','大阪','Tokyo','Osaka','新加坡','SG','Singapore','狮城','台湾','TW','Taiwan','台北','新北','彰化','韩国','KR','Korea','首尔','Seoul','马来','马来西亚','MY','Malaysia','吉隆坡','泰国','TH','Thailand','曼谷','越南','VN','Vietnam','菲律宾','PH','Philippines','印尼','印度尼西亚','ID','Indonesia','雅加达','印度','IN','India','柬埔寨','KH','Cambodia','尼泊尔','NP','Nepal','孟加拉','BD','Bangladesh','斯里兰卡','LK','巴基斯坦','PK','老挝','LA','Laos','缅甸','MM','Myanmar','蒙古','MN','Mongolia','亚洲','Asia','Pacific','亚太','APAC','KZ','哈萨克斯坦','UAE','AE','阿联酋','迪拜','Dubai','以色列','IL','Israel','澳门','MO','Macau']


def _hit(low, token):
    """短代码（<=3 个 ASCII 字母）按词边界匹配，避免 de/no/se/us/it 命中 node/server 等单词。"""
    t = token.lower().strip()
    if not t:
        return False
    if re.fullmatch(r'[a-z]{1,3}', t):
        return re.search(r'(?<![a-z])' + t + r'(?![a-z])', low) is not None
    return t in low


def region_of(name):
    low = (name or '').lower()
    for b in BAD:
        if _hit(low, b):
            return 'bad'
    if any(_hit(low, t) for t in ASIA):
        return 'asia'
    if any(_hit(low, t) for t in AMERICAS):
        return 'americas'
    if any(_hit(low, t) for t in EUROPE):
        return 'europe'
    return None


PREFER = None
STRICT = os.environ.get('STRICT_REGION', '').strip() in ('1', 'true', 'yes', 'on')


def rank(name):
    if PREFER in ('americas', 'europe', 'asia'):
        r = region_of(name)
        if r == 'bad':
            return 3
        if r == PREFER:
            return 0
        if r is None:
            return 2
        return 1
    low = (name or '').lower()
    for b in BAD:
        if _hit(low, b):
            return 3
    for g in GOOD:
        if _hit(low, g):
            return 0
    return 1


def valid(p):
    t = p.get('type')
    if not p.get('server') or not p.get('port'):
        return False
    if t == 'ss':
        return bool(p.get('cipher')) and p.get('password') is not None
    if t in ('vmess', 'vless'):
        return bool(p.get('uuid'))
    if t == 'trojan':
        return bool(p.get('password'))
    if t in ('hysteria2', 'hy2'):
        if p.get('obfs') and not p.get('obfs-password'):
            return False
        return bool(p.get('password'))
    return True


def dedupe(proxies):
    seen = set()
    out = []
    for p in proxies:
        k = (p.get('type'), p.get('server'), p.get('port'), p.get('uuid',''), p.get('password',''), p.get('cipher',''))
        if k in seen:
            continue
        seen.add(k)
        out.append(p)
    used = {}
    for p in out:
        base = p.get('name') or f"{p.get('type')}-{p.get('server')}"
        base = re.sub(r'[\r\n\t]+',' ', base).strip()[:120]
        n = base
        i = 2
        while n in used:
            n = f"{base} #{i}"
            i += 1
        used[n] = True
        p['name'] = n
    return out


def load_subs():
    proxies = []
    if not os.path.isdir(SUBS):
        return proxies
    for fn in sorted(os.listdir(SUBS)):
        fp = os.path.join(SUBS, fn)
        if not os.path.isfile(fp):
            continue
        try:
            with open(fp, 'r', encoding='utf-8', errors='ignore') as f:
                text = f.read()
            proxies.extend(parse_text(text))
        except Exception:
            pass
    return proxies


def tcp_probe(p, timeout=1.5):
    t = p.get('type')
    if t in ('hysteria2','hy2','tuic'):
        return True
    host = p.get('server')
    port = int(p.get('port', 0))
    if not host or not port:
        return False
    try:
        with socket.create_connection((host, port), timeout=timeout):
            return True
    except Exception:
        return False


def prefilter(proxies):
    proxies.sort(key=lambda p: (rank(p.get('name','')), p.get('name','')))
    if PREFER:
        pref = [p for p in proxies if rank(p.get('name','')) == 0]
        rest = [p for p in proxies if rank(p.get('name','')) != 0 and rank(p.get('name','')) != 3]
        import random
        random.seed(20240601)
        random.shuffle(rest)
        quota = int(MAX_CANDIDATES * 0.7)
        head = pref[:quota]
        if STRICT:
            # 严格模式：只保留所选地区的节点，宁可能用数归零也不混入其他大洲
            cand = head
            print(f'[gen] strict region on: {len(cand)} candidates from {PREFER} only', flush=True)
        else:
            cand = head + rest[:max(0, MAX_CANDIDATES - len(head))]
    else:
        cand = proxies[:MAX_CANDIDATES]
    alive = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=100) as ex:
        futs = {ex.submit(tcp_probe, p): p for p in cand}
        for fut in concurrent.futures.as_completed(futs):
            p = futs[fut]
            ok = False
            try:
                ok = fut.result()
            except Exception:
                ok = False
            if ok:
                alive.append(p)
    alive.sort(key=lambda p: (rank(p.get('name','')), p.get('name','')))
    return alive


def yaml_str(s):
    s = '' if s is None else str(s)
    if re.search(r'[:#\[\]{},&*?|\-<>=!%@`"\n\r\t]', s) or s.strip() != s or s == '' or s.lower() in ('true','false','null','yes','no'):
        return '"' + s.replace('\\','\\\\').replace('"','\\"') + '"'
    return s


def dump_proxy(p):
    out = ['  - name: ' + yaml_str(p['name'])]
    for k in ['type','server','port','cipher','password','uuid','alterId','udp','tls','servername','skip-cert-verify','network','client-fingerprint','flow','sni','obfs','obfs-password']:
        if k in p and p[k] is not None and p[k] != '':
            v = p[k]
            if isinstance(v, bool):
                out.append(f'    {k}: {"true" if v else "false"}')
            elif isinstance(v, int):
                out.append(f'    {k}: {v}')
            else:
                out.append(f'    {k}: {yaml_str(v)}')
    if 'alpn' in p and p['alpn']:
        out.append('    alpn:')
        for a in p['alpn']:
            out.append('      - ' + yaml_str(a))
    if 'ws-opts' in p:
        ws = p['ws-opts']
        out.append('    ws-opts:')
        out.append('      path: ' + yaml_str(ws.get('path','/')))
        hdrs = ws.get('headers') or {}
        if hdrs:
            out.append('      headers:')
            for hk,hv in hdrs.items():
                out.append(f'        {yaml_str(hk)}: {yaml_str(hv)}')
    if 'grpc-opts' in p:
        g = p['grpc-opts']
        out.append('    grpc-opts:')
        for gk,gv in g.items():
            out.append(f'      {gk}: {yaml_str(gv)}')
    if 'reality-opts' in p:
        r = p['reality-opts']
        out.append('    reality-opts:')
        for rk,rv in r.items():
            out.append(f'      {rk}: {yaml_str(rv)}')
    if 'h2-opts' in p:
        h = p['h2-opts']
        out.append('    h2-opts:')
        out.append('      path: ' + yaml_str(h.get('path','/')))
        host = h.get('host') or []
        if host:
            out.append('      host:')
            for hh in host:
                out.append('        - ' + yaml_str(hh))
    return '\n'.join(out)


DNS_BLOCK = 'dns:\n  enable: true\n  ipv6: false\n  enhanced-mode: fake-ip\n  fake-ip-range: 198.18.0.1/16\n  fake-ip-filter:\n    - "*.lan"\n    - "*.local"\n    - "+.msftconnecttest.com"\n    - "+.msftncsi.com"\n    - "stun.*.*"\n    - "time.*.com"\n  default-nameserver:\n    - 223.5.5.5\n    - 119.29.29.29\n  nameserver:\n    - https://dns.alidns.com/dns-query\n    - https://doh.pub/dns-query\n  nameserver-policy:\n    "+.steampowered.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamcommunity.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamstatic.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamcontent.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamserver.net":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steam-chat.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamgames.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamcdn-a.akamaihd.net":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamuserimages-a.akamaihd.net":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steampw.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamusercontent.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamchina.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.steamdeck.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.valvesoftware.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.valve.net":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.gaijin.net":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.gaijin.ru":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.gaijin.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.gjstg.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.warthunder.com":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.workbuddy.ai":\n      - 223.5.5.5\n      - 119.29.29.29\n    "+.codebuddy.ai":\n      - 223.5.5.5\n      - 119.29.29.29\n    \"+.tgalileo.com\":\n      - 223.5.5.5\n      - 119.29.29.29\n    \"+.cloudcachetci.com\":\n      - 223.5.5.5\n      - 119.29.29.29\n  fallback:\n    - https://1.1.1.1/dns-query\n    - https://8.8.8.8/dns-query\n  fallback-filter:\n    geoip: true\n    geoip-code: CN\n    ipcidr:\n      - 240.0.0.0/4'
RULES_BLOCK = 'rules:\n  # Steam：一律直连（游戏平台/下载/社区，避免代理劫持认证与 UDP）\n  - PROCESS-NAME,steam.exe,DIRECT\n  - PROCESS-NAME,steamwebhelper.exe,DIRECT\n  - PROCESS-NAME,steamservice.exe,DIRECT\n  - PROCESS-NAME,steamstart.exe,DIRECT\n  - PROCESS-NAME,gameoverlayui.exe,DIRECT\n  - PROCESS-NAME,gameoverlayui64.exe,DIRECT\n  - PROCESS-NAME,steamerrorreporter.exe,DIRECT\n  - PROCESS-NAME,steamerrorreporter64.exe,DIRECT\n  - PROCESS-NAME,streaming_client.exe,DIRECT\n  - PROCESS-NAME,steamcmd.exe,DIRECT\n  - DOMAIN-SUFFIX,steampowered.com,DIRECT\n  - DOMAIN-SUFFIX,steamcommunity.com,DIRECT\n  - DOMAIN-SUFFIX,steamstatic.com,DIRECT\n  - DOMAIN-SUFFIX,steamcontent.com,DIRECT\n  - DOMAIN-SUFFIX,steamserver.net,DIRECT\n  - DOMAIN-SUFFIX,steam-chat.com,DIRECT\n  - DOMAIN-SUFFIX,steamgames.com,DIRECT\n  - DOMAIN-SUFFIX,steamcdn-a.akamaihd.net,DIRECT\n  - DOMAIN-SUFFIX,steamuserimages-a.akamaihd.net,DIRECT\n  - DOMAIN-SUFFIX,steampw.com,DIRECT\n  - DOMAIN-SUFFIX,steamusercontent.com,DIRECT\n  - DOMAIN-SUFFIX,steamchina.com,DIRECT\n  - DOMAIN-SUFFIX,steamdeck.com,DIRECT\n  - DOMAIN-SUFFIX,valvesoftware.com,DIRECT\n  - DOMAIN-SUFFIX,valve.net,DIRECT\n  # 游戏/反作弊：一律直连（HTTP 代理会劫持认证与 UDP，导致 80130182）\n  - PROCESS-NAME,aces.exe,DIRECT\n  - PROCESS-NAME,launcher.exe,DIRECT\n  - DOMAIN-SUFFIX,gaijin.net,DIRECT\n  - DOMAIN-SUFFIX,gaijin.ru,DIRECT\n  - DOMAIN-SUFFIX,gaijin.com,DIRECT\n  - DOMAIN-SUFFIX,warthunder.com,DIRECT\n  - DOMAIN-SUFFIX,gjstg.com,DIRECT\n  - DOMAIN-KEYWORD,gaijin,DIRECT\n  # OpenAI 系固定走已实测可用的组\n  - DOMAIN-SUFFIX,openai.com,OPENAI\n  - DOMAIN-SUFFIX,chatgpt.com,OPENAI\n  - DOMAIN-SUFFIX,oaistatic.com,OPENAI\n  - DOMAIN-SUFFIX,oaiusercontent.com,OPENAI\n  - DOMAIN-SUFFIX,ai.com,OPENAI\n  # 局域网/国内直连\n  - GEOSITE,cn,DIRECT\n  - GEOIP,CN,DIRECT\n  # 其余全部走代理（通用模式）\n  - MATCH,PROXY'


def build_yaml(proxies):
    names = [p['name'] for p in proxies]
    all_names = names if names else ['DIRECT']
    lines = []
    lines.append('mixed-port: 7890')
    lines.append('allow-lan: true')
    lines.append('bind-address: "*"')
    lines.append('mode: rule')
    lines.append('log-level: warning')
    lines.append('external-controller: 127.0.0.1:9090')
    lines.append('client-fingerprint: chrome')
    lines.append('unified-delay: true')
    lines.append('tcp-concurrent: true')
    lines.append('profile:')
    lines.append('  store-selected: true')
    for ln in DNS_BLOCK.splitlines():
        lines.append(ln)
    lines.append('proxies:')
    for p in proxies:
        lines.append(dump_proxy(p))
    lines.append('proxy-groups:')
    first = all_names
    lines.append('  - name: PROXY')
    lines.append('    type: select')
    lines.append('    proxies:')
    for n in ['AUTO', 'OPENAI'] + first:
        lines.append('      - ' + yaml_str(n))
    lines.append('  - name: OPENAI')
    lines.append('    type: select')
    lines.append('    proxies:')
    for n in ['AUTO'] + first:
        lines.append('      - ' + yaml_str(n))
    lines.append('  - name: AUTO')
    lines.append('    type: url-test')
    lines.append('    url: https://www.gstatic.com/generate_204')
    lines.append('    interval: 300')
    lines.append('    tolerance: 100')
    lines.append('    proxies:')
    for n in first:
        lines.append('      - ' + yaml_str(n))
    for ln in RULES_BLOCK.splitlines():
        lines.append(ln)
    return '\n'.join(lines) + '\n'


def main():
    global PREFER
    arg = (sys.argv[1] if len(sys.argv) > 1 else '').strip().lower()
    if arg in ('americas', 'europe', 'asia'):
        PREFER = arg
    print(f'[gen] region preference: {PREFER or "none (auto)"}', flush=True)

    proxies = load_subs()
    proxies = [p for p in proxies if p.get('type') in ('ss','vmess','vless','trojan','hysteria2','hy2')]
    before = len(proxies)
    proxies = [p for p in proxies if valid(p)]
    print(f'[gen] dropped {before - len(proxies)} invalid nodes', flush=True)
    proxies = dedupe(proxies)
    print(f'[gen] loaded {len(proxies)} unique candidates', flush=True)

    cnt = {}
    for p in proxies:
        r = region_of(p.get('name','')) or 'other'
        cnt[r] = cnt.get(r, 0) + 1
    print('[gen] regions: ' + ', '.join(f'{k}={v}' for k, v in sorted(cnt.items())), flush=True)

    alive = prefilter(proxies)
    print(f'[gen] tcp alive {len(alive)}', flush=True)
    if not alive:
        print('[gen] no alive proxies, abort', flush=True)
        sys.exit(1)

    acnt = {}
    for p in alive:
        r = region_of(p.get('name','')) or 'other'
        acnt[r] = acnt.get(r, 0) + 1
    print('[gen] alive by region: ' + ', '.join(f'{k}={v}' for k, v in sorted(acnt.items())), flush=True)

    y = build_yaml(alive)
    with open(OUT, 'w', encoding='utf-8') as f:
        f.write(y)
    with open(os.path.join(ROOT, 'alive_full.json'), 'w', encoding='utf-8') as f:
        json.dump(alive, f, ensure_ascii=False)
    with open(os.path.join(ROOT, 'nodes.json'), 'w', encoding='utf-8') as f:
        json.dump([p['name'] for p in alive], f, ensure_ascii=False)
    print(f'[gen] wrote {OUT} with {len(alive)} proxies', flush=True)


if __name__ == '__main__':
    main()