#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Parse proxy share links into mihomo proxy dicts. Stdlib only."""
import base64, json, re, sys, urllib.parse, os

SS_CIPHERS = {
    "aes-128-gcm","aes-192-gcm","aes-256-gcm",
    "chacha20-ietf-poly1305","xchacha20-ietf-poly1305",
    "2022-blake3-aes-128-gcm","2022-blake3-aes-256-gcm",
    "aes-128-cfb","aes-192-cfb","aes-256-cfb","aes-128-ctr","aes-192-ctr","aes-256-ctr",
    "rc4-md5","chacha20-ietf","xchacha20","none"
}

SUPPORTED = {"ss","vmess","vless","trojan","hysteria2","hy2"}

def b64decode(s):
    s = s.strip().replace('-', '+').replace('_', '/')
    s += '=' * (-len(s) % 4)
    try:
        return base64.b64decode(s)
    except Exception:
        return b''

def b64decode_str(s):
    try:
        return b64decode(s).decode('utf-8', errors='ignore')
    except Exception:
        return ''

def safe_name(name, fallback):
    name = (name or '').strip()
    if not name:
        name = fallback
    name = re.sub(r'[\x00-\x1f\x7f\r\n\t]+', ' ', name)
    name = name.replace('"', "'").replace('\\', '/')
    name = re.sub(r'\s+', ' ', name).strip()
    return name[:120] if name else fallback

def parse_ss(url):
    raw = url[5:]
    name = ''
    if '#' in raw:
        raw, frag = raw.split('#', 1)
        name = urllib.parse.unquote(frag)
    raw = raw.split('?')[0]
    if '@' not in raw:
        decoded = b64decode_str(raw)
        raw = decoded
    m = re.match(r'^([^:]+):(.+)@\[?([^\]@]+)\]?:(\d+)$', raw)
    if not m:
        m = re.match(r'^([^:]+):(.+)@([^:@]+):(\d+)$', raw)
    if not m:
        return None
    cipher, password, host, port = m.group(1), m.group(2), m.group(3), m.group(4)
    cipher = cipher.strip().lower()
    if cipher not in SS_CIPHERS:
        dec2 = b64decode_str(cipher + ':' + password)
        m2 = re.match(r'^([^:]+):(.+)@\[?([^\]@]+)\]?:(\d+)$', dec2)
        if m2:
            cipher, password, host, port = m2.group(1), m2.group(2), m2.group(3), m2.group(4)
            cipher = cipher.strip().lower()
    if cipher not in SS_CIPHERS:
        return None
    try:
        port = int(port)
    except Exception:
        return None
    if not host or port <= 0 or port > 65535:
        return None
    return {
        'name': safe_name(name, f'ss-{host}-{port}'),
        'type': 'ss',
        'server': host.strip(),
        'port': port,
        'cipher': cipher,
        'password': password,
        'udp': True,
    }

def parse_vmess(url):
    raw = url[8:]
    try:
        obj = json.loads(b64decode_str(raw))
    except Exception:
        return None
    host = obj.get('add') or obj.get('host') or obj.get('address')
    port = obj.get('port')
    uuid = obj.get('id')
    if not host or not port or not uuid:
        return None
    try:
        port = int(port)
    except Exception:
        return None
    p = {
        'name': safe_name(obj.get('ps') or obj.get('name'), f'vmess-{host}-{port}'),
        'type': 'vmess',
        'server': str(host).strip(),
        'port': port,
        'uuid': str(uuid).strip(),
        'alterId': int(obj.get('aid') or 0),
        'cipher': obj.get('scy') or 'auto',
        'udp': True,
    }
    net = (obj.get('net') or 'tcp').lower()
    if net in ('ws','websocket'):
        p['network'] = 'ws'
        ws = {'path': obj.get('path') or '/'}
        hdrs = {}
        host_hdr = obj.get('host') or obj.get('sni')
        if host_hdr:
            hdrs['Host'] = host_hdr
        if hdrs:
            ws['headers'] = hdrs
        p['ws-opts'] = ws
    elif net == 'grpc':
        p['network'] = 'grpc'
        svc = obj.get('path') or obj.get('serviceName') or ''
        if svc:
            p['grpc-opts'] = {'grpc-service-name': svc}
    elif net == 'h2':
        p['network'] = 'h2'
        p['h2-opts'] = {'path': obj.get('path') or '/', 'host': [obj.get('host')] if obj.get('host') else []}
    tls = str(obj.get('tls') or '').lower()
    if tls == 'tls':
        p['tls'] = True
        sni = obj.get('sni') or obj.get('host')
        if sni:
            p['servername'] = sni
        if obj.get('fp'):
            p['client-fingerprint'] = obj.get('fp')
        alpn = obj.get('alpn')
        if alpn:
            if isinstance(alpn, str):
                alpn = [a.strip() for a in alpn.split(',') if a.strip()]
            if alpn:
                p['alpn'] = alpn
    return p

def parse_vless_trojan(url, proto):
    u = urllib.parse.urlsplit(url)
    name = urllib.parse.unquote(u.fragment or '')
    host = u.hostname
    port = u.port
    if not host or not port:
        return None
    q = dict(urllib.parse.parse_qsl(u.query, keep_blank_values=True))
    p = {
        'name': safe_name(name, f'{proto}-{host}-{port}'),
        'type': proto,
        'server': host,
        'port': int(port),
        'udp': True,
    }
    if proto == 'vless':
        p['uuid'] = urllib.parse.unquote(u.username or '')
        if not p['uuid']:
            return None
        flow = q.get('flow')
        if flow:
            p['flow'] = flow
    else:
        p['password'] = urllib.parse.unquote(u.username or '')
        if not p['password']:
            return None
    security = (q.get('security') or '').lower()
    sni = q.get('sni') or q.get('peer') or q.get('host')
    fp = q.get('fp')
    alpn = q.get('alpn')
    if alpn:
        alpn = [a.strip() for a in alpn.split(',') if a.strip()]
    if security == 'tls':
        p['tls'] = True
        if sni: p['servername'] = sni
        if fp: p['client-fingerprint'] = fp
        if alpn: p['alpn'] = alpn
    elif security == 'reality':
        p['tls'] = True
        if sni: p['servername'] = sni
        if fp: p['client-fingerprint'] = fp
        pbk = q.get('pbk')
        sid = q.get('sid') or ''
        if pbk:
            p['reality-opts'] = {'public-key': pbk, 'short-id': sid}
    net = (q.get('type') or q.get('net') or 'tcp').lower()
    if net == 'ws':
        p['network'] = 'ws'
        ws = {'path': urllib.parse.unquote(q.get('path') or '/')}
        host_hdr = q.get('host')
        if host_hdr:
            ws['headers'] = {'Host': host_hdr}
        p['ws-opts'] = ws
    elif net == 'grpc':
        p['network'] = 'grpc'
        svc = q.get('serviceName') or q.get('path') or ''
        if svc:
            p['grpc-opts'] = {'grpc-service-name': svc}
    if q.get('allowInsecure') in ('1','true') or q.get('insecure') in ('1','true'):
        p['skip-cert-verify'] = True
    return p

def parse_hysteria2(url):
    u = urllib.parse.urlsplit(url)
    name = urllib.parse.unquote(u.fragment or '')
    host = u.hostname
    port = u.port
    if not host or not port:
        return None
    q = dict(urllib.parse.parse_qsl(u.query, keep_blank_values=True))
    password = urllib.parse.unquote(u.username or '') or q.get('password') or ''
    p = {
        'name': safe_name(name, f'hy2-{host}-{port}'),
        'type': 'hysteria2',
        'server': host,
        'port': int(port),
        'password': password,
    }
    sni = q.get('sni')
    if sni: p['sni'] = sni
    if q.get('insecure') in ('1','true') or q.get('allowInsecure') in ('1','true'):
        p['skip-cert-verify'] = True
    obfs = q.get('obfs')
    if obfs:
        p['obfs'] = obfs
        if q.get('obfs-password'):
            p['obfs-password'] = q.get('obfs-password')
    alpn = q.get('alpn')
    if alpn:
        alpn = [a.strip() for a in alpn.split(',') if a.strip()]
        if alpn: p['alpn'] = alpn
    return p

def parse_line(line):
    line = line.strip()
    if not line or line.startswith('#'):
        return None
    low = line.lower()
    try:
        if low.startswith('ss://'):
            return parse_ss(line)
        if low.startswith('vmess://'):
            return parse_vmess(line)
        if low.startswith('vless://'):
            return parse_vless_trojan(line, 'vless')
        if low.startswith('trojan://'):
            return parse_vless_trojan(line, 'trojan')
        if low.startswith('hysteria2://') or low.startswith('hy2://'):
            if low.startswith('hy2://'):
                line = 'hysteria2://' + line[6:]
            return parse_hysteria2(line)
    except Exception:
        return None
    return None

def extract_links_from_text(text):
    text = text.strip()
    links = []
    for line in text.splitlines():
        line = line.strip()
        if '://' in line:
            links.append(line)
    if links:
        return links
    dec = b64decode_str(text)
    for line in dec.splitlines():
        line = line.strip()
        if '://' in line:
            links.append(line)
    return links

def parse_text(text):
    links = extract_links_from_text(text)
    out = []
    for l in links:
        p = parse_line(l)
        if p and p.get('type') in SUPPORTED:
            out.append(p)
    return out

def main():
    if len(sys.argv) < 2:
        print('usage: v2parse.py <file>', file=sys.stderr)
        sys.exit(2)
    src = sys.argv[1]
    if os.path.isfile(src):
        with open(src, 'r', encoding='utf-8', errors='ignore') as f:
            text = f.read()
    else:
        text = src
    out = parse_text(text)
    json.dump(out, sys.stdout, ensure_ascii=False)

if __name__ == '__main__':
    main()