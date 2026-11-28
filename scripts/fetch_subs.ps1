param([switch]$Europe,[switch]$Americas,[switch]$Force)
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $PSScriptRoot
$subs = Join-Path $root 'subs'
New-Item -ItemType Directory -Force -Path $subs | Out-Null
$M = 'https://gh-proxy.com/'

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

$sources = @()
$sources += $baseSources
if($Americas){ $sources += $amerSources }
if($Europe){ $sources += $euroSources }

$seenNames = @{}
$uniq = @()
foreach($s in $sources){ if(-not $seenNames.ContainsKey($s.name)){ $seenNames[$s.name]=$true; $uniq+=$s } }
$sources = $uniq

$ok = 0
foreach($s in $sources){
  $out = Join-Path $subs ($s.name + '.txt')
  # 45 分钟内已抓过的文件直接复用，避免重复点击菜单时又等一轮下载
  if(-not $Force -and (Test-Path $out)){
    $it = Get-Item $out
    if($it.Length -gt 64 -and ((Get-Date) - $it.LastWriteTime).TotalMinutes -lt 45){
      Write-Host "[sub] reuse $($s.name) $($it.Length)"
      $ok++
      continue
    }
  }
  Write-Host "[sub] get   $($s.name) ..."
  $done = $false
  for($try=1; $try -le 2 -and -not $done; $try++){
    if(Test-Path $out){ Remove-Item $out -Force -ErrorAction SilentlyContinue }
    & curl.exe -s -L --max-time 150 --retry 1 -A 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)' -o $out $s.url 2>$null | Out-Null
    $code = $LASTEXITCODE
    $len = 0
    if(Test-Path $out){ $len = (Get-Item $out).Length }
    if($code -eq 0 -and $len -gt 64){
      Write-Host "[sub] ok $($s.name) $len"; $ok++; $done = $true
    }else{
      if($try -ge 2){ Write-Host "[sub] fail $($s.name) curl=$code size=$len" }
      else { Start-Sleep -Milliseconds 900 }
    }
  }
}
Write-Host "[sub] done ok=$ok total=$($sources.Count)"
if($ok -lt 1){ exit 1 }