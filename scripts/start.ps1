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
  Start-Process -FilePath $exe -ArgumentList @('-d', $root, '-f', $cfg) -WorkingDirectory $root -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError $err | Out-Null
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