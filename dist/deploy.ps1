# 隐藏桌面 —— 本机部署脚本（在目标机器上运行）
#
# 做的事：
#   1. 把 dist 里的 exe/cmd 拷到本机（先在普通权限下拷到 %TEMP%，再提权拷进 Program Files）
#   2. 杀掉旧的 HiddenTray.exe / Console.exe
#   3. MD5 校验每个文件（不信 "OK"）
#   4. 写 console_entries.txt（已存在且没加 -Overwrite 就保留）
#   5. 设开机自启注册表，删老版本的 HiddenTray 项
#   6. 用普通权限（explorer）启动 HiddenTray.exe
#
# 用法（推荐走同目录的「部署到本机.cmd」，会自动带上 -Stage）：
#   powershell -NoProfile -ExecutionPolicy Bypass -File deploy.ps1 `
#       -Stage "$env:TEMP\hidden_desk_stage" `
#       -TargetDir "C:\Program Files\hidden_desk" `
#       -SunSpaceDir "Z:\library"
#
param(
    [string]$Stage = '',
    [string]$TargetDir = 'C:\Program Files\hidden_desk',
    [string]$SunSpaceDir = '',
    [switch]$Overwrite,
    [switch]$Elevated,
    [switch]$NoElevate,
    [switch]$SkipStop,
    [switch]$SkipAutostart,
    [switch]$SkipStart
)

$ErrorActionPreference = 'Stop'

$SrcDist = '\\192.168.31.90\sun_space\library\chocolate_factory\tool\hidden_desk\dist'

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Assert-Same($a, $b) {
    if ((Get-FileHash -Path $a -Algorithm MD5).Hash -ne (Get-FileHash -Path $b -Algorithm MD5).Hash) {
        throw "拷贝后不一致，失败：$b"
    }
}

# ---------- 阶段 1：普通权限，把 dist 落到 %TEMP% ----------
# 提权进程读共享盘（Z:/UNC）是不可靠的，所以这一步必须在普通权限做
if (-not $Stage) {
    $Stage = Join-Path $env:TEMP ('hidden_desk_stage_' + (Get-Date -Format 'HHmmss'))
    New-Item -ItemType Directory -Path $Stage -Force | Out-Null
    foreach ($n in 'HiddenTray.exe','Console.exe','启用开机自启.cmd','关闭开机自启.cmd',
                   'console_entries.txt.example') {
        Copy-Item -Path (Join-Path $SrcDist $n) -Destination $Stage -Force -ErrorAction Stop
    }
    Write-Host "[ok] 已从共享盘拷到 $Stage"
}

if (-not (Test-Path $Stage)) { throw "找不到暂存目录：$Stage" }

# ---------- 阶段 2：提权 ----------
if ((-not (Test-Admin)) -and (-not $NoElevate)) {
    $ps = Join-Path $env:TEMP 'hidden_desk_deploy.ps1'
    # 「部署到本机.cmd」已经先把脚本拷到 %TEMP% 了，这时 $PSCommandPath 和 $ps 是同一个文件，
    # 再 Copy-Item 会报 "Cannot overwrite the item with itself"
    $samePath = [string]::Equals([IO.Path]::GetFullPath($PSCommandPath),
                                 [IO.Path]::GetFullPath($ps),
                                 [StringComparison]::OrdinalIgnoreCase)
    if (-not $samePath) { Copy-Item -Path $PSCommandPath -Destination $ps -Force }
    $argList = @('-NoProfile','-ExecutionPolicy','Bypass','-File',"`"$ps`"",
                 '-Elevated','-Stage',"`"$Stage`"",'-TargetDir',"`"$TargetDir`"")
    if ($SunSpaceDir) { $argList += @('-SunSpaceDir', "`"$SunSpaceDir`"") }
    if ($Overwrite)     { $argList += '-Overwrite' }
    Write-Host "[i] 需要管理员权限，正在提权（会弹 UAC）..."
    Start-Process powershell -Verb RunAs -ArgumentList $argList
    exit 0
}

# ---------- 阶段 3：提权后正式部署 ----------
Write-Host "[i] 目标目录：$TargetDir"

Get-Process HiddenTray, Console -ErrorAction SilentlyContinue | ForEach-Object {
    if ($SkipStop) { return }
    Write-Host "[i] 结束进程 $($_.ProcessName) ($($_.Id))"
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
}
if (-not $SkipStop) { Start-Sleep -Milliseconds 800 }

if (-not (Test-Path $TargetDir)) {
    New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
}

$files = 'HiddenTray.exe','Console.exe','启用开机自启.cmd','关闭开机自启.cmd'
foreach ($n in $files) {
    $src = Join-Path $Stage $n
    $dst = Join-Path $TargetDir $n
    Copy-Item -Path $src -Destination $dst -Force -ErrorAction Stop
    Assert-Same $src $dst
    Write-Host ("[ok] {0}  {1}" -f $n, (Get-FileHash -Path $dst -Algorithm MD5).Hash)
}

# ---------- 配置 ----------
$entries = Join-Path $TargetDir 'console_entries.txt'
if ((Test-Path $entries) -and (-not $Overwrite)) {
    Write-Host "[i] 保留已有 console_entries.txt"
} else {
    $desktop = [Environment]::GetFolderPath('Desktop')
    $lines = @('# 桌面控制台入口：@explorer / @weixin 是内置，其它是 名称|路径',
               '# 行尾加 auto = 跟随启动器一起启动', '@explorer auto')
    if ($SunSpaceDir) { $lines += "sunspace|$SunSpaceDir" }
    $lines += "desktop|$desktop"
    [IO.File]::WriteAllLines($entries, $lines, (New-Object Text.UTF8Encoding($false)))
    Write-Host "[ok] 写入 console_entries.txt"
}

# ---------- 开机自启 ----------
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$exe = Join-Path $TargetDir 'HiddenTray.exe'
if ($SkipAutostart) {
    Write-Host '[i] 跳过开机自启设置'
} else {
    Set-ItemProperty -Path $runKey -Name 'HiddenDesk' -Value ('"' + $exe + '" --autostart')
    Remove-ItemProperty -Path $runKey -Name 'HiddenTray' -ErrorAction SilentlyContinue
    Write-Host "[ok] 开机自启：$exe --autostart"
}

# ---------- 启动（用 explorer 降回普通权限，别让微信/程序都以管理员跑） ----------
if ($SkipStart) {
    Write-Host '[i] 跳过启动'
} else {
    Start-Process -FilePath explorer.exe -ArgumentList ('"' + $exe + '"')
    Start-Sleep -Seconds 3
}

$runs = Get-CimInstance Win32_Process -Filter "Name='HiddenTray.exe' or Name='Console.exe'" |
        Select-Object ProcessId, Name, CommandLine
Write-Host "[ok] 当前进程："
$runs | Format-Table -AutoSize -Wrap | Out-String | Write-Host

Write-Host ''
Write-Host "[done] 部署完成。剩余手动步骤（如果需要）："
Write-Host "  - 托盘图标右键 -> 切到隐藏桌面，看看桌面控制台是否正常"
Write-Host "  - 要微信跟随启动：控制台里右键「微信」-> 勾「跟随启动」"
