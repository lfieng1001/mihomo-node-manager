param(
  [int]$VerifyTop = 30,
  [ValidateSet('auto','americas','europe','asia','all')][string]$Region = 'auto',
  [switch]$Europe,
  [switch]$Americas,
  [switch]$Asia,
  [switch]$StrictRegion,
  [switch]$ForceFetch
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$ProgressPreference = 'SilentlyContinue'

if($Europe -and $Americas){ $Region = 'all' }
elseif($Europe -and $Region -eq 'auto'){ $Region = 'europe' }
elseif($Americas -and $Region -eq 'auto'){ $Region = 'americas' }
elseif($Asia -and $Region -eq 'auto'){ $Region = 'asia' }
elseif($Asia -and $Region -ne 'auto'){ $Region = 'all' }

$root = $PSScriptRoot
. (Join-Path $PSScriptRoot 'scripts\pyenv.ps1')

Write-Host "=== region: $Region ==="
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'scripts\sysproxy-off.ps1') | Out-Null

Write-Host '[1/6] fetch subs'
$subsDir = Join-Path $root 'subs'
if($ForceFetch -and (Test-Path $subsDir)){ Get-ChildItem $subsDir -Filter *.txt -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne 'myvps.txt' } | Remove-Item -Force -ErrorAction SilentlyContinue }

# 订阅源在墙外，抓订阅这一步本身就需要一个能出网的通道。
# 若内核没在跑但已有可用配置，先把它起起来当跳板（不碰系统代理）。
$cfgPath0 = Join-Path $root 'config.yaml'
$listening = (Get-NetTCPConnection -State Listen -LocalPort 7890 -ErrorAction SilentlyContinue | Measure-Object).Count -gt 0
if(-not $listening -and (Test-Path $cfgPath0)){
  $cacheOk = (Get-ChildItem $subsDir -Filter *.txt -ErrorAction SilentlyContinue | Measure-Object).Count -gt 0 -and -not $ForceFetch
  if(-not $cacheOk){
    Write-Host '[1/6] 内核未运行，先用现有配置启动内核作为抓取跳板'
    try {
      & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\start.ps1') -NoSysProxy | Out-Null
      Start-Sleep -Seconds 1
    } catch { Write-Host '[1/6] 起内核失败，改为直连尝试' }
  }
}

$fargs = @()
if($Region -in @('europe','all')){ $fargs += '-Europe' }
if($Region -in @('americas','all')){ $fargs += '-Americas' }
if($Region -in @('asia','all')){ $fargs += '-Asia' }
if($ForceFetch){ $fargs += '-Force' }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\fetch_subs.ps1') @fargs
if($LASTEXITCODE -ne 0){ throw 'fetch_subs failed' }

Write-Host '[2/6] gen config'
$genArg = if($Region -in @('americas','europe','asia')){ $Region } else { 'auto' }
# 严格地区模式：只用所选地区的节点，抓不到就报 0 可用，不拿别的大洲凑数
if($StrictRegion){
  if($genArg -eq 'auto'){ throw '-StrictRegion 需要同时指定 -Region asia|americas|europe' }
  $env:STRICT_REGION = '1'
  Write-Host "[2/6] strict region: only $genArg nodes will be kept"
} else {
  Remove-Item Env:\STRICT_REGION -ErrorAction SilentlyContinue
}
& $py (Join-Path $root 'scripts\gen_config.py') $genArg
if($LASTEXITCODE -ne 0){ throw 'gen_config failed' }

Write-Host '[3/6] test config'
$exe = Join-Path $root 'core\bin\mihomo-windows-amd64-compatible.exe'
$cfgPath = Join-Path $root 'config.yaml'
$tested = $false
for($round = 1; $round -le 20; $round++){
  $out = & $exe -d $root -f $cfgPath -t 2>&1
  $code = $LASTEXITCODE
  if($code -eq 0){ $tested = $true; break }
  $text = ($out | Out-String)
  $m = [regex]::Match($text, 'proxy (\d+):')
  if(-not $m.Success){
    Write-Host $text
    throw 'config test failed (unknown reason)'
  }
  $idx = $m.Groups[1].Value
  $reason = ($text -split "`n" | Where-Object { $_ -match 'proxy \d+:' } | Select-Object -First 1)
  Write-Host "[3/6] reject proxy #$idx -> $reason"
  & $py (Join-Path $root 'scripts\rebuild.py') $idx | Out-Host
  if($LASTEXITCODE -ne 0){ throw 'rebuild failed' }
}
if(-not $tested){ throw 'config test failed after 20 rounds' }
Write-Host '[3/6] config test is successful'

Write-Host '[4/6] apply config (reload or start)'
$listening = $false
try{ $listening = [bool](Get-NetTCPConnection -State Listen -LocalPort 9090 -ErrorAction Stop) }catch{ $listening = $false }
$applied = $false
if($listening){
  & $py (Join-Path $root 'scripts\reload.py')
  if($LASTEXITCODE -eq 0){ $applied = $true; Write-Host '[4/6] hot reloaded' }
}
if(-not $applied){
  Get-Process mihomo* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
  Start-Sleep -Milliseconds 400
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\start.ps1') -NoSysProxy
  if($LASTEXITCODE -ne 0){ throw 'start failed' }
}
Start-Sleep -Seconds 2

Write-Host '[5/6] probe'
& $py (Join-Path $root 'scripts\probe.py')
if($LASTEXITCODE -ne 0){ throw 'probe failed' }

$alivePath = Join-Path $root 'alive.json'
$acnt = 0
if(Test-Path $alivePath){
  try { $acnt = @(Get-Content $alivePath -Raw -Encoding UTF8 | ConvertFrom-Json).Count } catch { $acnt = 0 }
}
if($acnt -lt 5){
  Write-Host "[5/6] only $acnt alive, retry probe with 12s timeout"
  $env:PROBE_TIMEOUT = '12000'
  & $py (Join-Path $root 'scripts\probe.py')
  Remove-Item Env:\PROBE_TIMEOUT -ErrorAction SilentlyContinue
  if(Test-Path $alivePath){
    try { $acnt = @(Get-Content $alivePath -Raw -Encoding UTF8 | ConvertFrom-Json).Count } catch { }
  }
  Write-Host "[5/6] after retry alive=$acnt"
}

Write-Host '[6/6] verify chatgpt'
& $py (Join-Path $root 'scripts\verify.py') $VerifyTop
if($LASTEXITCODE -ne 0){ throw 'verify failed' }

$okPath = Join-Path $root 'chatgpt_ok.json'
$ok = @()
if(Test-Path $okPath){ $ok = @(Get-Content $okPath -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object { $_ }) }
if($ok.Count -lt 1){
  Write-Host '[result] 0 usable for ChatGPT'
  exit 2
}
& $py (Join-Path $root 'scripts\pick.py')
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\sysproxy-on.ps1')
Write-Host "[result] $($ok.Count) usable for ChatGPT"
Write-Host "[result] selected: $($ok[0].name)"
