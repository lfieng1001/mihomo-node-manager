# 代理节点管理器 · mihomo-node-manager

> Windows 上的按钮式代理节点管理器。点一下，它自己去找能用的节点。

公开免费节点最大的问题是：**TCP 端口开着，协议已经死了**。批量测速工具经常报「全绿」，浏览器却打不开网页。
这个工具的做法是三级筛选 + 真实业务验证，只把**真的能打开 ChatGPT** 的节点交给你。

![主界面](docs/result.png)

## 为什么还要再造一个轮子

现成工具大多止步于「延迟数字好看」。可是延迟 200ms 的节点可能是死的，延迟 1800ms 的节点反而能用。
本项目的判定标准只有一条：`GET https://chatgpt.com/cdn-cgi/trace` 返回 200，且 `loc` 不是 `CN`。

## 它做了什么

点一个按钮，跑完六步，全程无人工干预：

1. **抓订阅** —— 多个公开订阅源，走 GitHub 镜像，单源失败不影响整体
2. **生成配置** —— 解析 `ss` / `vmess` / `vless` / `trojan` / `hysteria2`，去重、地区排序、字段合法性校验。坏节点在生成阶段就剔掉，避免一条烂配置让内核整体启动失败
3. **TCP 预筛** —— 几千个节点砍到几百个；`hysteria2` / `tuic` 这类 UDP 节点跳过预筛，避免误杀
4. **延迟测速** —— 并发打 `generate_204`，拿真实 RTT
5. **真实可达验证** —— 逐节点建立连接请求 ChatGPT，读 Cloudflare 落点
6. **锁定 + 启用** —— 把最快可用节点写进 `OPENAI` / `PROXY` / `AUTO` 分组，开启 Windows 系统代理

## 界面

深色按钮式 GUI，8 个操作一目了然：

| 按钮 | 作用 |
|---|---|
| 抓取美洲节点 / 抓取欧洲节点 | 跑完整流程，地区配额优先 |
| 美洲 + 欧洲 | 两边订阅源合并，节点池更大 |
| 用当前配置启用 | 不重新抓，直接用现有配置起内核 + 开代理 |
| 关闭系统代理 | 只关代理，内核继续在后台跑 |
| 连通性检测 | 实测 ChatGPT / Google / GitHub / YouTube |
| 查看运行状态 | 进程、端口、工作模式、当前节点 |
| 停止当前任务 | 中断进行中的抓取 / 测速（不会误杀内核） |

按钮都有悬停渐变、按下压暗和点击水波纹：

![点击动画](docs/hover.png)

日志按级别着色；底部跑马灯表示任务仍在跑，配「已 N 秒」计时，能区分「卡死了」和「在下载」。

一次真实抓取的完整输出（合并池，`[verify] usable 7`，最终锁定 `us 27@exclavevpn` 并把系统代理置为 `127.0.0.1:7890`）：

![一次完整抓取](docs/press.png)

## 一键安装

下载 `installer/ProxyManagerSetup.exe`，双击：

![安装程序](docs/setup.png)

它会在**干净的机器**上自动完成：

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

默认是**通用模式**，不是只给 ChatGPT 用：

```yaml
- GEOSITE,cn,DIRECT     # 国内站点直连
- GEOIP,CN,DIRECT       # 国内 IP 直连
- MATCH,PROXY           # 其余全部走代理
```

DNS 用 fake-ip + 国内 DoH，国外域名走 fallback，规避 DNS 污染和境内解析绕行。

## 目录结构

```
.
├── ProxyManager.exe            # 主程序（GUI，按钮式）
├── ProxyManager-cli.exe        # 命令行版，支持 ProxyManager-cli.exe 1|2|7
├── rescan.ps1                  # 六步全流程编排
├── on.ps1 / off.ps1            # 开关代理
├── proxy-on.bat / proxy-off.bat
├── scripts/
│   ├── pyenv.ps1               # 统一解析 python 解释器
│   ├── fetch_subs.ps1          # 抓订阅（含美洲 / 欧洲分组）
│   ├── gen_config.py           # 合并去重、地区排序、TCP 预筛、生成 config.yaml
│   ├── v2parse.py              # 分享链接解析器
│   ├── probe.py                # 延迟测速
│   ├── verify.py               # ChatGPT 真实可达验证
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
- 公开节点里能真正通过 ChatGPT 验证的通常只有个位数，属于正常现象
- 部分节点只能跑明文 HTTP、不能隧道 TLS，表现为 `SSL: UNEXPECTED_EOF_WHILE_READING`，直接淘汰

## 致谢

- 内核：[MetaCubeX/mihomo](https://github.com/MetaCubeX/mihomo)
- 规则数据：[MetaCubeX/meta-rules-dat](https://github.com/MetaCubeX/meta-rules-dat)
- 公开订阅源版权归各自维护者所有；本项目仅做客户端侧的解析、测速与验证

## 许可

MIT