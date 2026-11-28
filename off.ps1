# 关闭梯子：关系统代理 -> 停内核 -> 确认端口释放
$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

Write-Host '[1/3] disabling system proxy...'
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
Set-ItemProperty $k -Name ProxyEnable -Value 0
$sig = '[DllImport("wininet.dll")] public static extern bool InternetSetOption(IntPtr h,int o,IntPtr b,int l);'
$t = Add-Type -Namespace WinInet -Name Opt -MemberDefinition $sig -PassThru
[void]$t::InternetSetOption([IntPtr]::Zero,39,[IntPtr]::Zero,0)
[void]$t::InternetSetOption([IntPtr]::Zero,37,[IntPtr]::Zero,0)
Write-Host '  done'

Write-Host '[2/3] stopping mihomo...'
$p = Get-Process mihomo* -ErrorAction SilentlyContinue
if($p){ $p | Stop-Process -Force -ErrorAction SilentlyContinue; Write-Host '  stopped' } else { Write-Host '  not running' }

Write-Host '[3/3] checking port...'
Start-Sleep -Milliseconds 800
if(Get-NetTCPConnection -State Listen -LocalPort 7890 -ErrorAction SilentlyContinue){
    Write-Host '  WARN: 7890 still listening' -ForegroundColor Yellow
} else {
    Write-Host '  port 7890 released' -ForegroundColor Green
}
Write-Host ''
Write-Host 'proxy off, direct connection active' -ForegroundColor Green