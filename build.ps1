# 一键构建：GUI / CLI / 安装包
# 依赖：Windows 自带 .NET Framework 4.x csc.exe，无需安装 SDK
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not (Test-Path $csc)){ throw "找不到 csc.exe: $csc" }

Write-Host '[1/4] 编译 GUI (ProxyManager.exe)'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /out:"$root\ProxyManager.exe" `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll "$root\src\ProxyManagerGui.cs"
if($LASTEXITCODE -ne 0){ throw 'GUI 编译失败' }

Write-Host '[2/4] 编译命令行版 (ProxyManager-cli.exe)'
& $csc /nologo /target:exe /platform:anycpu /optimize+ /out:"$root\ProxyManager-cli.exe" `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll "$root\src\ProxyManager.cs"
if($LASTEXITCODE -ne 0){ throw 'CLI 编译失败' }

Write-Host '[3/4] 打包安装负载 payload.zip'
$stage = Join-Path $root 'installer\stage'
if(Test-Path $stage){ Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage, (Join-Path $stage 'scripts') -Force | Out-Null
$rootFiles = 'ProxyManager.exe','ProxyManager-cli.exe','rescan.ps1','on.ps1','off.ps1','proxy-on.vbs','proxy-off.vbs','proxy-on.bat','proxy-off.bat'
foreach($f in $rootFiles){ Copy-Item (Join-Path $root $f) (Join-Path $stage $f) -Force }
$scriptFiles = 'pyenv.ps1','enable.ps1','fetch_subs.ps1','start.ps1','stop.ps1','sysproxy-on.ps1','sysproxy-off.ps1',
               'gen_config.py','v2parse.py','probe.py','verify.py','pick.py','reload.py','rebuild.py','patch_steam_direct.py'
foreach($f in $scriptFiles){ Copy-Item (Join-Path $root "scripts\$f") (Join-Path $stage "scripts\$f") -Force }
$zip = Join-Path $root 'installer\payload.zip'
if(Test-Path $zip){ Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal

Write-Host '[4/4] 编译安装包 (installer\ProxyManagerSetup.exe)'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /out:"$root\installer\ProxyManagerSetup.exe" `
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "/resource:$zip,payload.zip" "$root\installer\Setup.cs"
if($LASTEXITCODE -ne 0){ throw '安装包编译失败' }

Write-Host ''
Write-Host '[ok] 构建完成：'
Get-ChildItem "$root\ProxyManager.exe","$root\ProxyManager-cli.exe","$root\installer\ProxyManagerSetup.exe" |
  Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize