# ============================================================================
#  WorkBuddy In Motion - 一键恢复
#  按 backup\map.txt 记录的原始位置，把每个被改写的快捷方式还原；
#  同时删掉安装脚本自己新建的入口。可重复执行，不会报错。
#  用法：restore.ps1 [-DryRun]
# ============================================================================
param([switch]$DryRun)
$ErrorActionPreference = "Stop"

$Root    = Split-Path -Parent $MyInvocation.MyCommand.Definition
$Backup  = Join-Path $Root "backup"
$Map     = Join-Path $Backup "map.txt"
$Desktop = [Environment]::GetFolderPath("Desktop")

$done = 0

function Restore-One($bakFile, $targetPath) {
    if (-not (Test-Path $bakFile)) { return }
    $dir = Split-Path -Parent $targetPath
    if ($dir -and -not (Test-Path $dir)) {
        Write-Host ("  目标目录不存在，跳过：{0}" -f $dir) -ForegroundColor Yellow
        return
    }
    Write-Host ("还原 {0}  ->  {1}" -f (Split-Path -Leaf $bakFile), $targetPath) -ForegroundColor Cyan
    if (-not $DryRun) { Copy-Item $bakFile $targetPath -Force }
    $script:done++
}

# ---- 1. 按 map.txt 精确还原 ----------------------------------------------
if (Test-Path $Map) {
    foreach ($line in (Get-Content $Map -Encoding UTF8)) {
        if (-not $line -or $line -notmatch "`t") { continue }
        $parts = $line -split "`t", 2
        Restore-One (Join-Path $Backup $parts[0]) $parts[1]
    }
} elseif (Test-Path $Backup) {
    # 兼容旧版备份：没有 map.txt 时按文件名猜位置
    foreach ($bak in (Get-ChildItem $Backup -Filter *.lnk -ErrorAction SilentlyContinue)) {
        if ($bak.Name -like "StartMenu_*") {
            Restore-One $bak.FullName (Join-Path $env:APPDATA ("Microsoft\Windows\Start Menu\Programs\" + $bak.Name.Substring(10)))
        } elseif ($bak.Name -like "Other_*") {
            Write-Host ("  无法定位 Other_ 备份的原路径，请人工处理：{0}" -f $bak.FullName) -ForegroundColor Yellow
        } elseif ($bak.Name -notlike "WorkBuddy_LauncherBackup*") {
            Restore-One $bak.FullName (Join-Path $Desktop $bak.Name)
        }
    }
}

# ---- 2. 删掉本脚本新建的入口 ---------------------------------------------
$marker = Join-Path $Backup "created.marker"
if (Test-Path $marker) {
    $name = (Get-Content $marker -Raw).Trim()
    if ($name) {
        $p = Join-Path $Desktop $name
        if (Test-Path $p) {
            Write-Host ("删除安装时新建的快捷方式：{0}" -f $p) -ForegroundColor Cyan
            if (-not $DryRun) { Remove-Item $p -Force }
            $done++
        }
    }
    if (-not $DryRun) { Remove-Item $marker -Force }
}

if ($done -eq 0) {
    Write-Host "没有可恢复的记录（backup 为空），当前无需处理。" -ForegroundColor Yellow
} else {
    Write-Host "恢复完成。" -ForegroundColor Green
}

# ---- 3. 列出当前状态便于确认 --------------------------------------------
# 只列「本次恢复涉及的路径」+ 两个默认位置，不写死任何个人目录
$Shell = New-Object -ComObject WScript.Shell
$probe = @(
    (Join-Path $Desktop "WorkBuddy.lnk"),
    (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\WorkBuddy.lnk")
)
if (Test-Path $Map) {
    foreach ($line in (Get-Content $Map -Encoding UTF8)) {
        if (-not $line -or $line -notmatch "`t") { continue }
        $probe += (($line -split "`t", 2)[1])
    }
}
foreach ($p in ($probe | Select-Object -Unique)) {
    if (Test-Path $p) {
        try {
            $s = $Shell.CreateShortcut($p)
            Write-Host ("  现状: {0}" -f $p) -ForegroundColor DarkGray
            Write-Host ("        -> {0}" -f $s.TargetPath) -ForegroundColor DarkGray
        } catch { }
    }
}
