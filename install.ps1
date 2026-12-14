# ============================================================================
#  WorkBuddy In Motion - 入口配置
#  把「你实际在点的那个 WorkBuddy 快捷方式」就地指向启动器（保留名称/图标/位置），
#  不新增多余图标；改动前完整备份，可一键 restore。
#
#  用法：
#    install.ps1                                 自动在桌面找 WorkBuddy 入口，找不到才新建
#    install.ps1 -ShortcutPath "C:\...\WorkBuddy.lnk"        改动指定的那一个（如 DeskBox 入口）
#    install.ps1 -ShortcutPath "..." -IncludeStartMenu       同时接管开始菜单里的 WorkBuddy.lnk
#    任意命令加 -DryRun 只看计划不改动
# ============================================================================
param(
    [string]$ShortcutPath = "",
    [switch]$DryRun,
    [switch]$Force,
    [switch]$IncludeStartMenu
)
$ErrorActionPreference = "Stop"

$Root   = Split-Path -Parent $MyInvocation.MyCommand.Definition
$Exe    = Join-Path $Root "dist\WorkBuddyLauncher.exe"
$Backup = Join-Path $Root "backup"
$Map    = Join-Path $Backup "map.txt"

if (-not (Test-Path $Exe)) { throw "缺少启动器：$Exe  请先运行 build.ps1" }
if (-not (Test-Path $Backup)) { New-Item -ItemType Directory -Path $Backup | Out-Null }

$Desktop = [Environment]::GetFolderPath("Desktop")
$Shell   = New-Object -ComObject WScript.Shell
# 启动器 EXE 内已嵌入官方 11 尺寸图标组，图标取 EXE 自身最稳
$IconPath = "$Exe,0"

function Read-Entry($path) {
    $s = $Shell.CreateShortcut($path)
    $h = @{
        Path     = $path
        Name     = [IO.Path]::GetFileName($path)
        Target   = $s.TargetPath
        Args     = $s.Arguments
        WD       = $s.WorkingDirectory
        Icon     = $s.IconLocation
        Desc     = $s.Description
        Style    = $s.WindowStyle
        Hotkey   = $s.Hotkey
        Shortcut = $s
    }
    return $h
}

function Show-Plan($title, $e) {
    Write-Host $title -ForegroundColor Cyan
    Write-Host ("  {0,-12} {1}" -f "Path",        $e.Path)
    Write-Host ("  {0,-12} {1}" -f "TargetPath",  $e.Target)
    Write-Host ("  {0,-12} {1}" -f "Arguments",   "[" + $e.Args + "]")
    Write-Host ("  {0,-12} {1}" -f "WorkingDir",  $e.WD)
    Write-Host ("  {0,-12} {1}" -f "Icon",        $e.Icon)
    Write-Host ("  {0,-12} {1}" -f "Description", $e.Desc)
    Write-Host ("  {0,-12} {1}" -f "WindowStyle", $e.Style)
}

function Save-Backup($entry, $prefix) {
    if ($prefix) { $bakName = $prefix + "_" + $entry.Name } else { $bakName = $entry.Name }
    $bakPath = Join-Path $Backup $bakName
    Copy-Item $entry.Path $bakPath -Force
    $line = $bakName + "`t" + $entry.Path
    if (Test-Path $Map) {
        $hit = Get-Content $Map -Encoding UTF8 | Where-Object { $_ -like ($bakName + "`t*") }
        if (-not $hit) { Add-Content -Path $Map -Value $line -Encoding UTF8 }
    } else {
        Set-Content -Path $Map -Value $line -Encoding UTF8
    }
    Write-Host ("  已备份 -> {0}" -f $bakPath) -ForegroundColor DarkGray
}

function Retarget($entry) {
    $s = $entry.Shortcut
    $s.TargetPath       = $Exe
    $s.Arguments        = ""
    $s.WorkingDirectory = $Root
    $s.IconLocation     = $IconPath
    $s.Save()
    Write-Host ("已指向启动器：{0}" -f $entry.Path) -ForegroundColor Green
}

# 之前由本脚本新建的桌面图标：改为接管别处入口时清掉，保证只有一个入口
function Remove-CreatedIcon($keepPath) {
    $mk = Join-Path $Backup "created.marker"
    if (-not (Test-Path $mk)) { return }
    $name = (Get-Content $mk -Raw).Trim()
    if (-not $name) { return }
    $p = Join-Path $Desktop $name
    if ((Test-Path $p) -and ($p -ne $keepPath)) {
        Write-Host ("清理本脚本早先新建的图标（改为接管原入口）：{0}" -f $p) -ForegroundColor Yellow
        if (-not $DryRun) {
            Remove-Item $p -Force
            Remove-Item $mk -Force
        }
    }
}

# ---- 1. 确定要改哪一个入口 ------------------------------------------------
$entry = $null
if ($ShortcutPath) {
    if (-not (Test-Path $ShortcutPath)) { throw "找不到指定快捷方式：$ShortcutPath" }
    $entry = Read-Entry $ShortcutPath
} else {
    foreach ($lnk in (Get-ChildItem $Desktop -Filter *.lnk -ErrorAction SilentlyContinue)) {
        $e = Read-Entry $lnk.FullName
        if ([string]::IsNullOrEmpty($e.Target)) { continue }
        if ($e.Target -ieq $Exe) { $entry = $e; break }
        if (([IO.Path]::GetFileNameWithoutExtension($e.Target) -match "WorkBuddy") -and ($e.Target -notmatch "Launcher")) {
            $entry = $e; break
        }
    }
}

# ---- 2. 已有入口：备份后就地改写 ------------------------------------------
if ($entry) {
    if (($entry.Target -ieq $Exe) -and (-not $Force)) {
        Write-Host "该快捷方式已经指向启动器，无需修改。" -ForegroundColor Green
        Write-Host ("  {0}" -f $entry.Path)
    } else {
        Show-Plan "将要改写的快捷方式（原值会完整备份）：" $entry
        if (-not $DryRun) {
            $prefix = ""
            if ($entry.Path -notlike (Join-Path $Desktop "*")) { $prefix = "Other" }
            if (-not ($entry.Target -ieq $Exe)) { Save-Backup $entry $prefix }
            Remove-CreatedIcon $entry.Path
            Retarget $entry
        }
    }
} else {
    # ---- 3. 一个都没有：才新建（唯一的一个） -------------------------------
    $newName = "WorkBuddy.lnk"
    $newPath = Join-Path $Desktop $newName
    if (Test-Path $newPath) { throw "$newPath 已存在但读取异常，请先人工检查；本次不做修改。" }

    Write-Host "桌面上没有 WorkBuddy 入口，将新建：" -ForegroundColor Cyan
    Write-Host ("  {0,-12} {1}" -f "Path", $newPath)
    Write-Host ("  {0,-12} {1}" -f "TargetPath", $Exe)

    if (-not $DryRun) {
        $s = $Shell.CreateShortcut($newPath)
        $s.TargetPath       = $Exe
        $s.Arguments        = ""
        $s.WorkingDirectory = $Root
        $s.IconLocation     = $IconPath
        $s.Description      = "WorkBuddy 默契伙伴启动器"
        $s.Save()
        Set-Content -Path (Join-Path $Backup "created.marker") -Value $newName -Encoding UTF8
        Write-Host ("已创建：{0}" -f $newPath) -ForegroundColor Green
    }
}

# ---- 4. 可选的开始菜单入口 -----------------------------------------------
if ($IncludeStartMenu) {
    $sm = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\WorkBuddy.lnk"
    if (Test-Path $sm) {
        $e2 = Read-Entry $sm
        if ($e2.Target -ieq $Exe) {
            Write-Host "开始菜单已指向启动器。" -ForegroundColor Green
        } else {
            Show-Plan "接管开始菜单入口：" $e2
            if (-not $DryRun) {
                Save-Backup $e2 "StartMenu"
                Retarget $e2
            }
        }
    } else {
        Write-Host "开始菜单没有 WorkBuddy.lnk，跳过。" -ForegroundColor DarkGray
    }
}
