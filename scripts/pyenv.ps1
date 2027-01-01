# 统一解析 python 解释器路径（被 rescan.ps1 / enable.ps1 点引用）
# 查找顺序：PROXY_PYTHON 环境变量 -> 安装目录 tools\python -> 运行环境自带 python -> 常见安装位置 -> PATH
$pyRoot = Split-Path -Parent $PSScriptRoot

# Windows 应用商店的 python.exe 只是个占位符（运行会提示 “Python was not found”），不能当作解释器；
# 其它候选也要能真正启动才算可用。
function Test-UsablePython([string]$p){
  if(-not $p){ return $false }
  if($p -match '\\WindowsApps\\'){ return $false }
  if(-not (Test-Path -LiteralPath $p -PathType Leaf)){ return $false }
  try{
    $null = & $p -c "import sys; sys.exit(0)" 2>$null
    return ($LASTEXITCODE -eq 0)
  }catch{ return $false }
}

$py = $env:PROXY_PYTHON
if($py -and -not (Test-UsablePython $py)){ $py = $null }

if(-not $py){
  $cands = New-Object System.Collections.Generic.List[string]
  $cands.Add((Join-Path $pyRoot 'tools\python\python.exe'))

  # DeepSeek Harness 等工具附带的 python 运行时：目录名随版本变化，动态查找
  $runtimeRoots = @()
  foreach($base in @(
    (Join-Path $env:USERPROFILE '.dsh\dsh-runtimes'),
    (Join-Path $env:LOCALAPPDATA 'dsh-runtimes')
  )){
    if($base -and (Test-Path -LiteralPath $base)){
      $runtimeRoots += @(Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    }
  }
  $runtimeRoots += @(
    'F:\dh\DSH NEXT\resources\runtime\x64\primary-runtime',
    (Join-Path ${env:ProgramFiles} 'DSH\runtime\x64\primary-runtime')
  )
  foreach($r in $runtimeRoots){
    if(-not $r -or -not (Test-Path -LiteralPath $r)){ continue }
    $deps = Join-Path $r 'dependencies'
    if(-not (Test-Path -LiteralPath $deps)){ continue }
    foreach($d in @(Get-ChildItem -LiteralPath $deps -Directory -Filter 'python*' -ErrorAction SilentlyContinue | Sort-Object Name -Descending)){
      $cands.Add((Join-Path $d.FullName 'python.exe'))
    }
  }

  foreach($v in '313','312','311'){
    $cands.Add((Join-Path $env:LOCALAPPDATA "Programs\Python\Python$v\python.exe"))
  }
  $cands.Add('C:\Python313\python.exe')
  $cands.Add('C:\Python312\python.exe')
  $cands.Add('C:\Python311\python.exe')

  foreach($c in $cands){
    if(Test-UsablePython $c){ $py = $c; break }
  }
}

if(-not $py){
  $cmd = Get-Command python.exe -All -ErrorAction SilentlyContinue |
    Where-Object { Test-UsablePython $_.Source } |
    Select-Object -First 1
  if($cmd){ $py = $cmd.Source }
}
if(-not $py){
  throw "[pyenv] 未找到可用的 python 解释器（已忽略 Windows 应用商店的 python.exe 占位程序）。请重新运行安装包（会自带 python），或设置环境变量 PROXY_PYTHON 指向 python.exe"
}
$env:PROXY_PYTHON = $py
# 避免 cp936 控制台下打印含 emoji 的节点名时抛 UnicodeEncodeError
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'
# 嵌入式 python 的 ._pth 处于 isolated 模式，不自动把脚本目录加入 sys.path，
# 这里显式补上 scripts 目录，保证 gen_config 能 import v2parse
$env:PYTHONPATH = (Join-Path $pyRoot 'scripts')
