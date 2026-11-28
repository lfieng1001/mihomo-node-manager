$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
$sys = Join-Path $PSScriptRoot 'sysproxy-off.ps1'
if(Test-Path $sys){ & $sys }
Get-Process mihomo* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
Write-Host '[stop] done'