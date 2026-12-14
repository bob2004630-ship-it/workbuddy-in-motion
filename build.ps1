# ============================================================================
#  WorkBuddy In Motion - 一键编译
#  只用 Windows 自带的 .NET Framework 4.x 编译器，无需安装 SDK
#
#  用法： powershell -ExecutionPolicy Bypass -File build.ps1
#  产物： dist\WorkBuddyLauncher.exe
# ============================================================================
$ErrorActionPreference = "Stop"

$Root   = Split-Path -Parent $MyInvocation.MyCommand.Definition
$SrcDir = Join-Path $Root "src"
$Dist   = Join-Path $Root "dist"
$Assets = Join-Path $Root "assets"
$Exe    = Join-Path $Dist "WorkBuddyLauncher.exe"

$Fw   = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$Csc  = Join-Path $Fw "csc.exe"
$Wpf  = Join-Path $Fw "WPF"
$Xaml = Join-Path $Fw "System.Xaml.dll"

# ---- 1. 检查工具链 --------------------------------------------------------
if (-not (Test-Path $Csc))  { throw "找不到编译器：$Csc（需要 .NET Framework 4.x）" }
if (-not (Test-Path $Xaml)) { throw "找不到 System.Xaml.dll：$Xaml" }
foreach ($dll in @("PresentationFramework.dll", "PresentationCore.dll", "WindowsBase.dll",
                   "UIAutomationClient.dll", "UIAutomationTypes.dll")) {
    if (-not (Test-Path (Join-Path $Wpf $dll))) { throw "缺少 WPF 程序集：$dll" }
}

# ---- 2. 源码（Content.cs 放文案/配色/节奏，WorkBuddyLauncher.cs 放实现）----
$Sources = @()
foreach ($f in @("Customize.cs", "WorkBuddyLauncher.cs")) {
    $p = Join-Path $SrcDir $f
    if (-not (Test-Path $p)) { throw "缺少源文件：$p" }
    $Sources += $p
}

# ---- 3. 中文字体（可选：有就嵌入，没有就用系统雅黑）----------------------
$Font = Join-Path $Assets "fonts\canger-shuyuan-w05.ttf"
$EmbedArgs = @()
if (Test-Path $Font) {
    if ($Font -match ' ') { throw "工程路径不要带空格（字体嵌入参数限制）：$Font" }
    $EmbedArgs = @("/resource:$Font,WB.Font.CangerW05.ttf")
    $FontNote = "已嵌入 " + (Split-Path -Leaf $Font)
} else {
    $FontNote = "未找到 assets\fonts\canger-shuyuan-w05.ttf，将使用系统微软雅黑"
}

# ---- 4. 图标 / 清单 -------------------------------------------------------
$Icon = Join-Path $Assets "workbuddy.ico"
$Mani = Join-Path $Assets "app.manifest"
if (-not (Test-Path $Icon)) { throw "缺少图标：$Icon" }
if (-not (Test-Path $Mani)) { throw "缺少清单：$Mani" }

if (-not (Test-Path $Dist)) { New-Item -ItemType Directory -Path $Dist | Out-Null }
if (Test-Path $Exe) { Remove-Item $Exe -Force }

# ---- 5. 编译（每个数组元素 = 一个参数，避免逗号被拆开）--------------------
$cscArgs = @(
    "/nologo"
    "/target:winexe"
    "/optimize+"
    "/platform:x64"
    "/langversion:5"
    "/codepage:65001"
    "/win32icon:$Icon"
    "/win32manifest:$Mani"
) + $EmbedArgs + @(
    "/r:$Wpf\PresentationFramework.dll"
    "/r:$Wpf\PresentationCore.dll"
    "/r:$Wpf\WindowsBase.dll"
    "/r:$Wpf\UIAutomationClient.dll"
    "/r:$Wpf\UIAutomationTypes.dll"
    "/r:$Xaml"
    "/out:$Exe"
) + $Sources

Write-Host "Compiling WorkBuddy In Motion ..." -ForegroundColor Cyan
Write-Host ("  font: " + $FontNote) -ForegroundColor DarkGray

& $Csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "编译失败（csc 退出码 $LASTEXITCODE）" }
if (-not (Test-Path $Exe)) { throw "编译失败：没有生成 EXE" }

$info = Get-Item $Exe
Write-Host ("Built OK  ->  {0}  ({1:N0} bytes)" -f $info.FullName, $info.Length) -ForegroundColor Green
