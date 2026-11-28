# 统一解析 python 解释器路径（被 rescan.ps1 / enable.ps1 点引用）
# 查找顺序：PROXY_PYTHON 环境变量 -> 安装目录 tools\python -> 常见安装位置 -> PATH
$pyRoot = Split-Path -Parent $PSScriptRoot

$py = $env:PROXY_PYTHON
if($py -and -not (Test-Path $py)){ $py = $null }

if(-not $py){
  $cands = @(
    (Join-Path $pyRoot 'tools\python\python.exe'),
    'E:\opl\.dsh\DSH NEXT\resources\runtime\x64\primary-runtime\dependencies\python\python.exe',
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python311\python.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python312\python.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python313\python.exe'),
    'C:\Python311\python.exe',
    'C:\Python312\python.exe'
  )
  foreach($c in $cands){
    if($c -and (Test-Path $c)){ $py = $c; break }
  }
}

if(-not $py){
  $cmd = Get-Command python.exe -ErrorAction SilentlyContinue
  if($cmd){ $py = $cmd.Source }
}
if(-not $py){
  throw "[pyenv] 未找到 python 解释器。请重新运行安装包（会自带 python），或设置环境变量 PROXY_PYTHON 指向 python.exe"
}
$env:PROXY_PYTHON = $py
# 避免 cp936 控制台下打印含 emoji 的节点名时抛 UnicodeEncodeError
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'
# 嵌入式 python 的 ._pth 处于 isolated 模式，不自动把脚本目录加入 sys.path，
# 这里显式补上 scripts 目录，保证 gen_config 能 import v2parse
$env:PYTHONPATH = (Join-Path $pyRoot 'scripts')