param([switch]$Europe,[switch]$Americas,[switch]$Asia,[switch]$Force)
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $PSScriptRoot
$subs = Join-Path $root 'subs'
New-Item -ItemType Directory -Force -Path $subs | Out-Null
$M = 'https://gh-proxy.com/'

# 下载订阅本身需要能出网。内核在跑就拿它当跳板，否则强制直连——
# 不能依赖继承来的 HTTP_PROXY，内核一停它指向死端口，所有源都会 curl=7。
$usingProxy = $false
try {
  $tcp = New-Object System.Net.Sockets.TcpClient
  $usingProxy = $tcp.ConnectAsync('127.0.0.1', 7890).Wait(400)
  $tcp.Close()
} catch { $usingProxy = $false }
if($usingProxy){ Write-Host "[sub] net  本地内核运行中（代理仅作兜底）" }
else { Write-Host "[sub] net  本地内核未运行（仅直连）" }

$baseSources = @(
  @{name='Pawdroid';      url=($M+'https://raw.githubusercontent.com/Pawdroid/Free-servers/main/sub')},
  @{name='freefq';        url=($M+'https://raw.githubusercontent.com/freefq/free/master/v2')},
  @{name='ermaozi';       url=($M+'https://raw.githubusercontent.com/ermaozi/get_subscribe/main/subscribe/v2ray.txt')},
  @{name='ripaojiedian';  url=($M+'https://raw.githubusercontent.com/ripaojiedian/freenode/main/sub')},
  @{name='peasoft';       url=($M+'https://raw.githubusercontent.com/peasoft/NoMoreWalls/master/list.txt')},
  @{name='ts-sf';         url=($M+'https://raw.githubusercontent.com/ts-sf/fly/main/v2')}
)

$amerSources = @(
  @{name='amer-eternity';  url=($M+'https://raw.githubusercontent.com/mahdibland/ShadowsocksAggregator/master/Eternity')},
  @{name='amer-submerge';  url=($M+'https://raw.githubusercontent.com/mahdibland/V2RayAggregator/master/sub/sub_merge.txt')},
  @{name='amer-aliilapro'; url=($M+'https://raw.githubusercontent.com/ALIILAPRO/v2rayNG-Config/main/server.txt')},
  @{name='amer-rooster';   url=($M+'https://raw.githubusercontent.com/roosterkid/openproxylist/main/V2RAY_RAW.txt')},
  @{name='amer-autoproxy'; url=($M+'https://raw.githubusercontent.com/w1770946466/Auto_proxy/main/Long_term_subscription_num')}
)

$euroSources = @(
  @{name='euro-tgparse';   url=($M+'https://raw.githubusercontent.com/Surfboardv2ray/TGParse/main/splitted/mixed')},
  @{name='euro-aliilapro'; url=($M+'https://raw.githubusercontent.com/ALIILAPRO/v2rayNG-Config/main/sub.txt')},
  @{name='euro-eternity';  url=($M+'https://raw.githubusercontent.com/mahdibland/ShadowsocksAggregator/master/Eternity')}
)

# 亚洲没有像 mahdibland 那种干净的「按洲分文件」源，只能补几个大型混池，
# 再靠 gen_config.py 的 ASIA 地区表把 日/新/台/韩 排到最前面。
$asiaSources = @(
  @{name='asia-mhdit';   url=($M+'https://raw.githubusercontent.com/MhdiTaheri/V2rayCollector/main/sub/mix')},
  @{name='asia-azadnet'; url=($M+'https://raw.githubusercontent.com/AzadNetCH/Clash/main/AzadNet.txt')},
  @{name='asia-matin';   url=($M+'https://raw.githubusercontent.com/MatinGhanbari/v2ray-configs/main/subscriptions/v2ray/super-sub.txt')},
  @{name='asia-kwin';    url=($M+'https://raw.githubusercontent.com/Kwinshadow/TelegramV2rayCollector/main/sublinks/mix.txt')},
  @{name='asia-tgparse'; url=($M+'https://raw.githubusercontent.com/Surfboardv2ray/TGParse/main/splitted/mixed')},
  @{name='asia-alii';    url=($M+'https://raw.githubusercontent.com/ALIILAPRO/v2rayNG-Config/main/sub.txt')}
)

$sources = @()
$sources += $baseSources
if($Americas){ $sources += $amerSources }
if($Europe){ $sources += $euroSources }
if($Asia){ $sources += $asiaSources }

$seenNames = @{}
$uniq = @()
foreach($s in $sources){ if(-not $seenNames.ContainsKey($s.name)){ $seenNames[$s.name]=$true; $uniq+=$s } }
$sources = $uniq

function Invoke-Fetch([string]$mode){
  $count = 0
  $fail = 0
  foreach($s in $script:srcList){
    $out = Join-Path $subs ($s.name + '.txt')
    if(-not $Force -and (Test-Path $out)){
      $it = Get-Item $out
      if($it.Length -gt 64 -and ((Get-Date) - $it.LastWriteTime).TotalMinutes -lt 45){
        Write-Host "[sub] reuse $($s.name) $($it.Length)"
        $count++
        continue
      }
    }
    Write-Host "[sub] get   $($s.name) ..."
    $done = $false
    for($try=1; $try -le 2 -and -not $done; $try++){
      if(Test-Path $out){ Remove-Item $out -Force -ErrorAction SilentlyContinue }
      $curlArgs = @('-s','-L','--max-time','150','--retry','1',
        '-A','Mozilla/5.0 (Windows NT 10.0; Win64; x64)','-o',$out)
      if($mode -eq 'proxy'){ $curlArgs += @('-x','http://127.0.0.1:7890') }
      else { $curlArgs += @('--noproxy','*') }
      $curlArgs += $s.url
      & curl.exe @curlArgs 2>$null | Out-Null
      $code = $LASTEXITCODE
      $len = 0
      if(Test-Path $out){ $len = (Get-Item $out).Length }
      if($code -eq 0 -and $len -gt 64){
        Write-Host "[sub] ok $($s.name) $len"; $count++; $done = $true; $fail = 0
      }else{
        $fail++
        if($try -ge 2){ Write-Host "[sub] fail $($s.name) curl=$code size=$len" }
        else { Start-Sleep -Milliseconds 900 }
      }
    }
  }
  return $count
}

$script:srcList = $sources

# 先直连：镜像站在本机网络里常常是直接可达的，能省一次代理转发、也不受坏节点拖累。
Write-Host "[sub] net  直连优先"
$ok = Invoke-Fetch 'direct'

# 直连全军覆没（或一个都没拿到）再退回本地代理
if($ok -lt 1 -and $usingProxy){
  Write-Host "[sub] net  直连不通，改走本地代理 127.0.0.1:7890 重试"
  $ok = Invoke-Fetch 'proxy'
}
elseif($ok -lt 1 -and -not $usingProxy){
  Write-Host "[sub] net  直连不通，且本地内核未运行，无代理可退"
}

Write-Host "[sub] done ok=$ok total=$($sources.Count)"
if($ok -lt 1){
  if(-not $usingProxy){
    Write-Host "[sub] 提示：订阅镜像被墙且本地内核没运行。先点『用当前配置启用』起内核当跳板，再抓。" -ForegroundColor Yellow
  } else {
    Write-Host "[sub] 提示：直连与本地代理都不通，多半是当前节点已废。换节点或改用『亚洲 + 美洲 + 欧洲』再试。" -ForegroundColor Yellow
  }
  exit 1
}
exit 0
