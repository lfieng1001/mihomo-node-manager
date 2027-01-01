# 代理节点管理器 · mihomo-node-manager

> Windows 上的按钮式代理节点管理器。点一下，它自己去找节点、测速、验证、开启系统代理。
> **整机上网**：国内站点直连，其余全部走代理。

![主界面](docs/result.png)

公开免费节点最大的问题是：**TCP 端口开着，协议已经死了**。批量测速工具经常报「全绿」，浏览器却打不开网页。
这个工具的做法是三级筛选 + 真实业务验证：先砍掉死端口，再测真实延迟，最后一对一发真实 HTTPS 请求确认能出网。
验证通过的节点会被锁进代理分组并接到 Windows 系统代理上，**从浏览器到命令行、从 Steam 到 Docker，凡是认系统代理的程序全部生效**。

## 泛用性：它管的是整台机器的外网

默认就是**通用代理模式**，不是给某一家网站定制的白名单：

```yaml
- GEOSITE,cn,DIRECT     # 国内站点直连（不打代理，保持本地速度）
- GEOIP,CN,DIRECT       # 国内 IP 直连
- MATCH,PROXY           # 其余全部走代理
```

所以下列场景都是开箱即用，不需要为每个站点单独配置：

| 场景 | 走法 |
|---|---|
| Google / YouTube / X / Reddit / Wikipedia | 代理 |
| GitHub / GitLab / Stack Overflow / npm / PyPI / Docker Hub | 代理 |
| ChatGPT / Claude / Gemini 等 AI 服务 | 代理（并单独收进 `OPENAI` 分组，见下） |
| Telegram 网页版、各类海外 SaaS 后台 | 代理 |
| 哔哩哔哩 / 淘宝 / 百度 / 微信 / 国内 CDN | 直连 |
| `git clone` / `curl` / `pip install` / `npm i`（设了 `HTTP_PROXY` 时） | 按上面的规则自动分流 |

**为什么还单独留一个 `OPENAI` 分组？** 因为 Cloudflare 对 AI 站点的风控最狠：同一个节点能打开 Google，却可能被 ChatGPT 直接拒绝。
所以把 AI 相关域名单独放到一个分组里，可以给它换更干净的出口，而不影响其他站点。这是"多一层保险"，不是"只服务它"。

**AI 站点在这里是探针，不是用途。** 免费节点的验证默认打 `chatgpt.com/cdn-cgi/trace`——因为它最严苛，能过它的节点，
Google / GitHub / YouTube 基本都能过。如果你只想要能上 Google/GitHub 的宽松节点池，把探针换掉即可：

```powershell
$env:VERIFY_URL = 'https://www.google.com/generate_204'
powershell -ExecutionPolicy Bypass -File .\rescan.ps1 -Region americas
```

命令行还支持按地区跑，`-Region` 取 `asia` / `americas` / `europe` / `all` / `auto`：

```powershell
powershell -ExecutionPolicy Bypass -File .\rescan.ps1 -Region asia -VerifyTop 40
```

## 为什么还要再造一个轮子

现成工具大多止步于「延迟数字好看」。可是延迟 200ms 的节点可能是死的，延迟 1800ms 的节点反而能用。
本项目的判定标准是一条真实请求：默认 `GET https://chatgpt.com/cdn-cgi/trace` 返回 200、且 `loc` 不是 `CN`（可换成任意目标，见上）。

## 它做了什么

点一个按钮，跑完六步，全程无人工干预：

1. **抓订阅** —— 多个公开订阅源，走 GitHub 镜像，单源失败不影响整体
2. **生成配置** —— 解析 `ss` / `vmess` / `vless` / `trojan` / `hysteria2`，去重、地区排序、字段合法性校验。坏节点在生成阶段就剔掉，避免一条烂配置让内核整体启动失败
3. **TCP 预筛** —— 几千个节点砍到几百个；`hysteria2` / `tuic` 这类 UDP 节点跳过预筛，避免误杀
4. **延迟测速** —— 并发打 `generate_204`，拿真实 RTT
5. **真实可达验证** —— 逐节点一对一发起真实 HTTPS 请求，确认能出网
6. **锁定 + 启用** —— 把最快可用节点写进 `OPENAI` / `PROXY` / `AUTO` 分组，开启 Windows 系统代理

## 界面

深色按钮式 GUI，11 个操作一目了然：

| 按钮 | 作用 |
|---|---|
| 重扫免费节点池 | 强制重抓全部免费订阅（忽略 45 分钟缓存）、重建配置并全量测速验证，一键换掉整池失效节点（保留 `subs\myvps.txt`） |
| 抓取亚洲节点 | 日 / 韩 / 新 / 台优先，走亚洲池 + 混池筛地区 |
| 抓取美洲节点 / 抓取欧洲节点 | 跑完整流程，地区配额优先 |
| 亚洲 + 美洲 + 欧洲 | 三洲订阅源合并，节点池最大 |
| 用当前配置启用 | 不重新抓，直接用现有配置起内核 + 开代理 |
| 关闭系统代理 | 只关代理，内核继续在后台跑 |
| 连通性检测 | 实测 ChatGPT / Google / GitHub / YouTube |
| 查看运行状态 | 进程、端口、工作模式、当前节点 |
| 停止当前任务 | 中断进行中的抓取 / 测速（不会误杀内核） |
| 关闭内核 | 停止 mihomo 进程，并一并关闭系统代理（恢复直连）；需要时再用「用当前配置启用」启动 |

地区优先级由 `scripts/gen_config.py` 的 `ASIA` / `AMERICAS` / `EUROPE` 三张表决定：
选中的地区排最前（配额 70%），其余地区顺延，`BAD` 表里的（中国 / 香港 / 俄罗斯 / 伊朗）直接丢弃——
**香港不入池**不是嫌它慢，而是它的出口和大陆一样会被 OpenAI 直接拒绝。

按钮都有悬停渐变、按下压暗和点击水波纹；日志按级别着色，底部跑马灯表示任务仍在跑，配「已 N 秒」计时，能区分「卡死了」和「在下载」。

右上角三个状态胶囊常驻显示：**内核**（是否运行）、**系统代理**（是否开启 + 地址）、**局域网**（本机 IP，每 3 秒刷新）。
换 WiFi、路由器重新分配地址、开机后 IP 变了，胶囊会自己更新成新地址，并可以在日志里留一条变更提示：

```
[提示] 局域网 IP 已变化：192.168.124.12 → 192.168.0.37（手机端 WiFi 代理需改成 192.168.0.37:7890）
```

![局域网 IP 显示](docs/lan-ip.png)

## 手机 / 局域网共享

不装任何 App、不需要美区账号，让 iPhone / iPad / 另一台电脑借用这台机器的出口上网：

1. 电脑上确认右上角「局域网」胶囊是青色（有 IP）。没有就说明没联网或只连了虚拟网卡。
2. 手机连**同一个 WiFi**，`设置 → 无线局域网 → 点该 WiFi 右边的 ⓘ → 配置代理 → 手动`。
3. 填 `服务器 = 胶囊里那个 IP`，`端口 = 7890`，认证留空，保存。

配套的配置项（`config.yaml` 顶层，`gen_config.py` 重新生成时也会带上）：

```yaml
allow-lan: true      # 允许局域网内其他设备连进来
bind-address: "*"    # 监听所有网卡，而不只是 127.0.0.1
```

如果连不上，先看 Windows 防火墙是否拦了 7890：

```powershell
New-NetFirewallRule -DisplayName "mihomo-7890" -Direction Inbound -Protocol TCP -LocalPort 7890 -Action Allow
```

限制：电脑必须开着、内核必须跑着；只对同一 WiFi 生效，切到蜂窝网络就失效。想彻底脱离电脑，需要在手机上装 Shadowrocket / sing-box 这类能做 TUN 的客户端。

一次真实抓取的完整输出（合并池，`[verify] usable 7`，最终锁定 `us 27@exclavevpn`，系统代理置为 `127.0.0.1:7890`）：

![一次完整抓取](docs/press.png)

## 一键安装

下载 `installer/ProxyManagerSetup.exe`，双击：

![安装程序](docs/setup.png)


- 下载 **mihomo 内核** v1.19.34（四个 GitHub 镜像顺次回退）
- 下载 **geo 规则数据**（`geoip.metadb` / `Country.mmdb` / `geosite.dat` / `geoip.dat`）
- 下载**嵌入式 Python 3.11**（npmmirror → 华为云 → python.org），目标机不用装任何东西
- 创建桌面快捷方式、注册卸载项（「应用和功能」里能卸）

占用约 120 MB，只写用户目录，**不需要管理员权限**。

命令行安装：

```bat
ProxyManagerSetup.exe /S /D=D:\ProxyManager      :: 静默装到指定目录
ProxyManagerSetup.exe /S /NOSHORTCUT             :: 静默装、不建快捷方式
:: 静默模式日志：%TEMP%\pmsetup-silent.log
```

## 分流规则

规则很短，因为不需要背白名单——**只有国内是例外，其余默认走代理**（见上文「泛用性」）。
DNS 用 fake-ip + 国内 DoH，国外域名走 fallback，规避 DNS 污染和境内解析绕行。

想让某个站点强制走代理或强制直连，往 `config.yaml` 的 `rules` 顶部加一行即可，例如：

```yaml
- DOMAIN-SUFFIX,example.com,PROXY    # 这个站一定走代理
- DOMAIN-SUFFIX,corp.internal,DIRECT # 内网域名一定直连
```

**已内置直连白名单**（规则在 `rules` 最顶部，`gen_config.py` 重新生成配置时也会保留）：

- **Steam**：`steam.exe` / `steamwebhelper.exe` / `steamservice.exe` / `gameoverlayui*.exe` 等进程，以及 `steampowered.com`、`steamcommunity.com`、`steamstatic.com`、`steamcontent.com`、`steamserver.net`、`steampw.com` 等域名全部 `DIRECT`，同时用国内 DNS 解析、写进 Windows 系统代理绕过列表。`scripts\patch_steam_direct.py` 负责打这个补丁（幂等，`--apply` 校验+热重载+刷新系统代理）。
- **游戏/反作弊**：`aces.exe` / `launcher.exe`（战争雷霆）及 `gaijin.*`、`warthunder.com` 直连，避免代理劫持认证与 UDP。

## 目录结构

```
.
├── ProxyManager.exe            # 主程序（GUI，按钮式）
├── ProxyManager-cli.exe        # 命令行版，支持 ProxyManager-cli.exe 1|2|7
├── rescan.ps1                  # 六步全流程编排
├── on.ps1 / off.ps1            # 开关代理
├── proxy-on.vbs / proxy-off.vbs   # 双击静默开关代理，不弹黑窗（推荐）
├── proxy-on.bat / proxy-off.bat   # 同上，命令行用；内部转到 vbs 隐藏执行
├── scripts/
│   ├── pyenv.ps1               # 统一解析 python 解释器
│   ├── fetch_subs.ps1          # 抓订阅（含美洲 / 欧洲分组）
│   ├── gen_config.py           # 合并去重、地区排序、TCP 预筛、生成 config.yaml
│   ├── v2parse.py              # 分享链接解析器
│   ├── probe.py                # 延迟测速
│   ├── verify.py               # 真实可达验证（VERIFY_URL 可换目标）
│   ├── pick.py                 # 锁定节点到分组
│   ├── reload.py               # 9090 API 热重载配置
│   ├── rebuild.py              # 剔除坏节点后重建配置
│   └── start/stop/sysproxy-*.ps1
├── src/
│   ├── ProxyManagerGui.cs      # GUI 源码（WinForms 自绘）
│   └── ProxyManager.cs         # 命令行版源码
├── installer/
│   ├── Setup.cs                # 安装程序源码
│   └── ProxyManagerSetup.exe   # 编译产物
└── docs/                       # 截图
```

## 自己构建

需要 Windows 自带的 .NET Framework 4.x 编译器 `csc.exe`，不需要装 SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物：`ProxyManager.exe`、`ProxyManager-cli.exe`、`installer\ProxyManagerSetup.exe`。

## 环境要求

- Windows 10 / 11 x64
- 不需要管理员权限，不需要预装 Python、不需要装 .NET Runtime

## 它不做的事

- **不提供节点**，只负责筛选和验证公开订阅里的节点
- 不碰 VPS 服务端；想要长期稳定请参考 `scripts/deploy-vps.sh`（自建 Hysteria2 + VLESS-Reality）
- 免费节点寿命以小时计，失效了再点一次按钮就行

## 已知限制

- 免费订阅源经常整站 404，脚本会跳过失败源继续跑
- 用 ChatGPT 当探针时，能通过的通常只有个位数——这是**探针严格**，不是工具弱。换成 `www.google.com/generate_204` 之类的宽松目标，可用节点会多一个量级
- 部分节点只能跑明文 HTTP、不能隧道 TLS，表现为 `SSL: UNEXPECTED_EOF_WHILE_READING`，直接淘汰
- 只用 HTTP 代理方式（`127.0.0.1:7890`）；不认系统代理的应用需要在自身设置里手填这个地址
- 局域网共享依赖电脑持续开机；笔记本合盖休眠后手机侧代理会断

## 常见问题

**点「抓取节点」立刻失败，日志里全是 `[sub] fail xxx curl=7 size=0`？**
说明当前既没有可用的出站通道，订阅源又都在墙外。抓订阅这一步本身就需要外网，所以脚本现在会先探测 `127.0.0.1:7890`：
在监听就走它，不在监听就显式 `--noproxy "*"` 直连（不再沿用环境里可能残留的 `HTTP_PROXY`，那是「内核停了但 `https_proxy` 还指着 7890」的经典死锁）。
如果两边都不通，先点「用当前配置启用」把内核起起来当跳板，再抓。

**服务端报 `0 usable`？**
这一批免费节点真的全废了，换一次（或换『美洲 + 欧洲』）再跑。想放宽标准就用宽松探针：

```powershell
$env:VERIFY_URL = 'https://www.google.com/generate_204'
powershell -ExecutionPolicy Bypass -File .\rescan.ps1 -Region europe -VerifyTop 80
```

## 致谢

- 内核：[MetaCubeX/mihomo](https://github.com/MetaCubeX/mihomo)
- 规则数据：[MetaCubeX/meta-rules-dat](https://github.com/MetaCubeX/meta-rules-dat)
- 公开订阅源版权归各自维护者所有；本项目仅做客户端侧的解析、测速与验证

## 许可

MIT
