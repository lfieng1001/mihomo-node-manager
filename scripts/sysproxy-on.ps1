$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
Set-ItemProperty -Path $path -Name ProxyEnable -Value 1
Set-ItemProperty -Path $path -Name ProxyServer -Value '127.0.0.1:7890'
Set-ItemProperty -Path $path -Name ProxyOverride -Value '<local>;localhost;127.*;10.*;172.16.*;172.17.*;172.18.*;172.19.*;172.20.*;172.21.*;172.22.*;172.23.*;172.24.*;172.25.*;172.26.*;172.27.*;172.28.*;172.29.*;172.30.*;172.31.*;192.168.*;steampowered.com;*.steampowered.com;steamcommunity.com;*.steamcommunity.com;steamstatic.com;*.steamstatic.com;steamcontent.com;*.steamcontent.com;steamserver.net;*.steamserver.net;steam-chat.com;*.steam-chat.com;steamgames.com;*.steamgames.com;steamcdn-a.akamaihd.net;*.steamcdn-a.akamaihd.net;steamuserimages-a.akamaihd.net;*.steamuserimages-a.akamaihd.net;steampw.com;*.steampw.com;steamusercontent.com;*.steamusercontent.com;steamchina.com;*.steamchina.com;steamdeck.com;*.steamdeck.com;valvesoftware.com;*.valvesoftware.com;valve.net;*.valve.net'

# 命令行工具（curl / git / pip / npm）只认环境变量，不认 WinINET，所以同步一份到用户环境变量
[Environment]::SetEnvironmentVariable('HTTP_PROXY',  'http://127.0.0.1:7890', 'User')
[Environment]::SetEnvironmentVariable('HTTPS_PROXY', 'http://127.0.0.1:7890', 'User')
[Environment]::SetEnvironmentVariable('NO_PROXY',    '127.0.0.1,localhost,::1', 'User')
$env:HTTP_PROXY  = 'http://127.0.0.1:7890'
$env:HTTPS_PROXY = 'http://127.0.0.1:7890'
$env:NO_PROXY    = '127.0.0.1,localhost,::1'

# 通知系统与正在运行的程序：设置变了
$sig = '[DllImport("wininet.dll")] public static extern bool InternetSetOption(IntPtr h,int o,IntPtr b,int l); ' +
       '[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,UIntPtr w,string l,uint f,uint t,out IntPtr r);'
$t = Add-Type -Namespace WinApi -Name ProxyOn -MemberDefinition $sig -PassThru
[void]$t::InternetSetOption([IntPtr]::Zero, 39, [IntPtr]::Zero, 0)
[void]$t::InternetSetOption([IntPtr]::Zero, 37, [IntPtr]::Zero, 0)
$res = [IntPtr]::Zero
[void]$t::SendMessageTimeout([IntPtr]0xffff, 0x001A, [UIntPtr]::Zero, 'Environment', 2, 3000, [ref]$res)

Write-Host '[proxy] on 127.0.0.1:7890'
