# 开启梯子：起内核 -> 等端口 -> 开系统代理 -> 测试 ChatGPT
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$root = $PSScriptRoot
$exe  = Join-Path $root 'core\bin\mihomo-windows-amd64-compatible.exe'
$cfg  = Join-Path $root 'config.yaml'

Write-Host '[1/4] checking mihomo...'
$proc = Get-Process mihomo* -ErrorAction SilentlyContinue
if(-not $proc){
    if(-not (Test-Path $exe)){ Write-Host "  missing exe: $exe"; exit 1 }
    if(-not (Test-Path $cfg)){ Write-Host "  missing config, run rescan.ps1 first"; exit 1 }
    $logDir = Join-Path $root 'logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    # cmd /c 重定向 + CREATE_NO_WINDOW：日志照写文件，但不弹控制台窗口
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $env:ComSpec
    $psi.Arguments = '/c ""{0}" -d "{1}" -f "{2}" > "{3}" 2> "{4}""' -f $exe, $root, $cfg, (Join-Path $logDir 'mihomo.log'), (Join-Path $logDir 'mihomo.err.log')
    $psi.WorkingDirectory = $root
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError  = $true
    $proc = [System.Diagnostics.Process]::Start($psi)
    try { $proc.StandardOutput.Close() } catch {}
    try { $proc.StandardError.Close() } catch {}
    Write-Host '  started'
} else { Write-Host '  already running' }

Write-Host '[2/4] waiting port 7890...'
$ok = $false
for($i=0;$i -lt 30;$i++){
    Start-Sleep -Milliseconds 500
    if(Get-NetTCPConnection -State Listen -LocalPort 7890 -ErrorAction SilentlyContinue){ $ok=$true; break }
}
if(-not $ok){ Write-Host '  timeout, see logs\mihomo.log'; exit 1 }
Write-Host '  port 7890 listening'

Write-Host '[3/4] enabling system proxy...'
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
Set-ItemProperty $k -Name ProxyEnable  -Value 1
Set-ItemProperty $k -Name ProxyServer  -Value '127.0.0.1:7890'
Set-ItemProperty $k -Name ProxyOverride -Value '<local>;localhost;127.*;192.168.*;10.*;172.16.*;172.17.*'
$sig = '[DllImport("wininet.dll")] public static extern bool InternetSetOption(IntPtr h,int o,IntPtr b,int l);'
$t = Add-Type -Namespace WinInet -Name Opt -MemberDefinition $sig -PassThru
[void]$t::InternetSetOption([IntPtr]::Zero,39,[IntPtr]::Zero,0)
[void]$t::InternetSetOption([IntPtr]::Zero,37,[IntPtr]::Zero,0)
Write-Host '  system proxy -> 127.0.0.1:7890'

Write-Host '[4/4] testing chatgpt...'
Start-Sleep -Milliseconds 800
try{
    $r = Invoke-WebRequest 'https://chatgpt.com/cdn-cgi/trace' -UseBasicParsing -TimeoutSec 15
    $loc = ($r.Content -split "`n" | Where-Object { $_ -like 'loc=*' }) -join ''
    Write-Host ("  OK  status={0}  {1}" -f $r.StatusCode, $loc) -ForegroundColor Green
}catch{
    Write-Host ("  chatgpt test failed: {0}" -f $_.Exception.Message) -ForegroundColor Yellow
    Write-Host '  proxy is on; if site still fails, re-run rescan.ps1 to switch node'
}