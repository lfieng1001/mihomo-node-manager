param([switch]$NoSysProxy)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'core\bin\mihomo-windows-amd64-compatible.exe'
$cfg = Join-Path $root 'config.yaml'
$logDir = Join-Path $root 'logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$listen = Get-NetTCPConnection -State Listen -LocalPort 7890 -ErrorAction SilentlyContinue
if(-not $listen){
  if(-not (Test-Path $exe)){ throw "mihomo exe missing: $exe" }
  if(-not (Test-Path $cfg)){ throw "config missing: $cfg" }
  $log = Join-Path $logDir 'mihomo.log'
  $err = Join-Path $logDir 'mihomo.err.log'
  # 用 WMI Win32_Process.Create 隐藏启动内核（ShowWindow=0）：
  # 进程挂在 WmiPrvSE 下，不会继承调用方（rescan 管道 / GUI）的 stdout 句柄，
  # 否则调用方会一直等这条管道关闭而卡住；同时不会闪黑框，日志由 cmd 重定向进文件。
  $cmdLine = '/c ""{0}" -d "{1}" -f "{2}" > "{3}" 2> "{4}""' -f $exe, $root, $cfg, $log, $err
  try {
    $startup = New-CimInstance -ClassName Win32_ProcessStartup -Property @{ ShowWindow = [uint16]0 } -ClientOnly
    $res = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
      CommandLine = ('"{0}" {1}' -f $env:ComSpec, $cmdLine)
      CurrentDirectory = $root
      ProcessStartupInformation = $startup
    }
    if($res.ReturnValue -ne 0){ throw "Win32_Process.Create ReturnValue=$($res.ReturnValue)" }
  } catch {
    throw "mihomo launch failed: $_"
  }
  $ok = $false
  for($i=0;$i -lt 40;$i++){
    Start-Sleep -Milliseconds 500
    if(Get-NetTCPConnection -State Listen -LocalPort 7890 -ErrorAction SilentlyContinue){ $ok=$true; break }
  }
  if(-not $ok){ throw "mihomo failed to listen on 7890; see $log and $err" }
  Write-Host '[start] mihomo started'
}else{
  Write-Host '[start] mihomo already listening'
}
if(-not $NoSysProxy){ & (Join-Path $PSScriptRoot 'sysproxy-on.ps1') }
