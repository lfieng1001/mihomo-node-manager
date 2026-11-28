param()
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'pyenv.ps1')

Write-Host '=== 使用当前 config.yaml 启用代理（不重新抓取）==='
$api = Get-NetTCPConnection -State Listen -LocalPort 9090 -ErrorAction SilentlyContinue
if($api){
  Write-Host '[enable] 内核已在运行，热重载当前配置'
  & $py (Join-Path $root 'scripts\reload.py') | Out-Host
  if($LASTEXITCODE -ne 0){ throw 'reload failed' }
}else{
  Write-Host '[enable] 内核未运行，启动 mihomo'
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\start.ps1') -NoSysProxy
  if($LASTEXITCODE -ne 0){ throw 'start failed' }
}
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\sysproxy-on.ps1')
if($LASTEXITCODE -ne 0){ throw 'sysproxy-on failed' }
Write-Host '[enable] 已启用系统代理 127.0.0.1:7890'