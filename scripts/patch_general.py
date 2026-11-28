import io, os, re

ROOT = r'E:\GPT\proxy'
GEN = os.path.join(ROOT, 'scripts', 'gen_config.py')
CFG = os.path.join(ROOT, 'config.yaml')

NEW_BUILD = '''def build_yaml(proxies):
    names = [p['name'] for p in proxies]
    all_names = names if names else ['DIRECT']
    lines = []
    lines.append('mixed-port: 7890')
    lines.append('allow-lan: false')
    lines.append('bind-address: 127.0.0.1')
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
    # 全部节点进 PROXY，保证任意节点都能被选中（避免 Selector update error: proxy not exist）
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
    return '\\n'.join(lines) + '\\n'
'''

DNS_BLOCK_TEXT = '''dns:
  enable: true
  ipv6: false
  enhanced-mode: fake-ip
  fake-ip-range: 198.18.0.1/16
  fake-ip-filter:
    - "*.lan"
    - "*.local"
    - "+.msftconnecttest.com"
    - "+.msftncsi.com"
    - "stun.*.*"
    - "time.*.com"
  default-nameserver:
    - 223.5.5.5
    - 119.29.29.29
  nameserver:
    - https://dns.alidns.com/dns-query
    - https://doh.pub/dns-query
  fallback:
    - https://1.1.1.1/dns-query
    - https://8.8.8.8/dns-query
  fallback-filter:
    geoip: true
    geoip-code: CN
    ipcidr:
      - 240.0.0.0/4'''

RULES_BLOCK_TEXT = '''rules:
  # OpenAI 系固定走已实测可用的组
  - DOMAIN-SUFFIX,openai.com,OPENAI
  - DOMAIN-SUFFIX,chatgpt.com,OPENAI
  - DOMAIN-SUFFIX,oaistatic.com,OPENAI
  - DOMAIN-SUFFIX,oaiusercontent.com,OPENAI
  - DOMAIN-SUFFIX,ai.com,OPENAI
  # 局域网/国内直连
  - GEOSITE,cn,DIRECT
  - GEOIP,CN,DIRECT
  # 其余全部走代理（通用模式）
  - MATCH,PROXY'''

def patch_gen():
    src = io.open(GEN, encoding='utf-8').read()
    start = src.index('def build_yaml(proxies):')
    end = src.index('def main():')
    if 'DNS_BLOCK' not in src[:start]:
        src = src[:start] + "DNS_BLOCK = " + repr(DNS_BLOCK_TEXT) + "\nRULES_BLOCK = " + repr(RULES_BLOCK_TEXT) + "\n\n" + src[start:]
        # 重新定位
        start = src.index('def build_yaml(proxies):')
        end = src.index('def main():')
    src = src[:start] + NEW_BUILD + "\n" + src[end:]
    io.open(GEN, 'w', encoding='utf-8', newline='\n').write(src)
    print('[gen_config.py] build_yaml replaced')

def patch_cfg():
    src = io.open(CFG, encoding='utf-8').read()
    i = src.index('\ndns:')
    j = src.index('\nproxies:')
    src = src[:i] + '\n' + DNS_BLOCK_TEXT + src[j:]
    k = src.index('\nrules:')
    src = src[:k] + '\n' + RULES_BLOCK_TEXT + '\n'
    io.open(CFG, 'w', encoding='utf-8', newline='\n').write(src)
    print('[config.yaml] dns + rules replaced')

patch_gen()
patch_cfg()
