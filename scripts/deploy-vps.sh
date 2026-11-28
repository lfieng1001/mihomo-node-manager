#!/usr/bin/env bash
# 长期方案：在一台 VPS 上一键自建 Hysteria2 + VLESS-Reality（sing-box）
# 适用：Debian 12 / Ubuntu 22.04+，root 权限，需放通 TCP 8443 与 UDP 443
# 用法：bash deploy-vps.sh [你的域名]
#   域名仅用于 Reality 的 SNI（伪装目标），可留空，默认 www.microsoft.com
# 输出：两条分享链接，追加到本地 <安装目录>\subs\myvps.txt 后重新抓取即可纳入节点池
set -euo pipefail

DOMAIN="${1:-www.microsoft.com}"
HY2_PORT=443
VLESS_PORT=8443
SNI="$DOMAIN"

command -v curl >/dev/null || { echo "缺少 curl"; exit 1; }
[ "$(id -u)" = "0" ] || { echo "请用 root 运行"; exit 1; }

echo "[1/6] 安装 sing-box"
if ! command -v sing-box >/dev/null; then
  bash <(curl -fsSL https://sing-box.app/install.sh)
fi
SINGBOX=$(command -v sing-box)
echo "       $($SINGBOX --version | head -n1)"

echo "[2/6] 生成密钥与密码"
HY2_PASS=$(head -c 24 /dev/urandom | base64 | tr -d '/+=' | head -c 24)
KP=$("$SINGBOX" generate reality-keypair)
PRIV=$(echo "$KP" | awk '/PrivateKey/{print $2}')
PUB=$(echo "$KP"  | awk '/PublicKey/{print $2}')
SHORTID=$(head -c 4 /dev/urandom | od -An -tx1 | tr -d ' \n')
UUID=$(cat /proc/sys/kernel/random/uuid)
echo "       ok"

echo "[3/6] 申请 TLS 证书（Hysteria2 必须）"
mkdir -p /etc/sing-box/certs
if [ ! -f /etc/sing-box/certs/cert.pem ]; then
  apt-get update -qq && apt-get install -y -qq openssl >/dev/null
  openssl req -x509 -newkey rsa:2048 -nodes -days 3650 \
    -keyout /etc/sing-box/certs/key.pem -out /etc/sing-box/certs/cert.pem \
    -subj "/CN=$SNI" >/dev/null 2>&1
fi

echo "[4/6] 写入配置 /etc/sing-box/config.json"
cat > /etc/sing-box/config.json <<JSON
{
  "log": { "level": "warn" },
  "inbounds": [
    {
      "type": "hysteria2",
      "tag": "hy2-in",
      "listen": "::",
      "listen_port": $HY2_PORT,
      "users": [ { "password": "$HY2_PASS" } ],
      "masquerade": "https://$SNI",
      "tls": {
        "enabled": true,
        "server_name": "$SNI",
        "alpn": [ "h3" ],
        "certificate_path": "/etc/sing-box/certs/cert.pem",
        "key_path": "/etc/sing-box/certs/key.pem"
      }
    },
    {
      "type": "vless",
      "tag": "vless-in",
      "listen": "::",
      "listen_port": $VLESS_PORT,
      "users": [ { "uuid": "$UUID", "flow": "xtls-rprx-vision" } ],
      "tls": {
        "enabled": true,
        "server_name": "$SNI",
        "reality": {
          "enabled": true,
          "handshake": { "server": "$SNI", "server_port": 443 },
          "private_key": "$PRIV",
          "short_id": [ "$SHORTID" ]
        }
      }
    }
  ],
  "outbounds": [ { "type": "direct", "tag": "direct" } ]
}
JSON

echo "[5/6] 启动并设置开机自启"
cat > /etc/systemd/system/sing-box.service <<'UNIT'
[Unit]
Description=sing-box service
After=network.target nss-lookup.target

[Service]
User=root
ExecStart=/usr/local/bin/sing-box -D /var/lib/sing-box -C /etc/sing-box run
Restart=on-failure
RestartSec=5
LimitNOFILE=infinity

[Install]
WantedBy=multi-user.target
UNIT
mkdir -p /var/lib/sing-box
systemctl daemon-reload
systemctl enable --now sing-box
sleep 1
systemctl --no-pager --lines=0 status sing-box | head -n 5

echo "[6/6] 分享链接"
IP=$(curl -fsS https://api.ip.sb/ip || curl -fsS https://ifconfig.me || echo "YOUR_SERVER_IP")
IP=$(echo "$IP" | tr -d '[:space:]')
cat <<TXT

---- 复制下面两行到本机 <安装目录>\subs\myvps.txt ----
hysteria2://$HY2_PASS@$IP:$HY2_PORT/?sni=$SNI&insecure=1#MyVPS-Hysteria2
vless://$UUID@$IP:$VLESS_PORT/?encryption=none&security=reality&sni=$SNI&fp=chrome&pbk=$PUB&sid=$SHORTID&flow=xtls-rprx-vision&type=tcp#MyVPS-VLESS-Reality
--------------------------------------------------------

防火墙记得放通：TCP $VLESS_PORT、UDP $HY2_PORT
若用云厂商安全组，请到控制台另外放行。

TXT