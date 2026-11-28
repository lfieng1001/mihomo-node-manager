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
  # 用 cmd /c 重定向 + CREATE_NO_WINDOW 启动内核：既把日志写进文件，
  # 又不会像 Start-Process 那样先弹出一个控制台窗口再隐藏（那一下就是「闪黑窗」）。
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = $env:ComSpec
  $psi.Arguments = '/c ""{0}" -d "{1}" -f "{2}" > "{3}" 2> "{4}""' -f $exe, $root, $cfg, $log, $err
  $psi.WorkingDirectory = $root
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  # 不把本进程的 stdout 管道继承给内核：否则调用方（GUI）会一直等这条管道关闭，
  # 表现为任务日志已结束却迟迟不返回。cmd 自己把内核输出重定向进了日志文件。
  $psi.RedirectStandardOutput = $true
  $psi.RedirectStandardError = $true
  $proc = [System.Diagnostics.Process]::Start($psi)
  try { $proc.StandardOutput.Close() } catch {}
  try { $proc.StandardError.Close() } catch {}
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