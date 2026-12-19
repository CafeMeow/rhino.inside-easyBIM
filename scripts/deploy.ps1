param(
    [string]$EasyBimHome = $env:EasyBimHome,

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [ValidateSet("7", "8")]
    [string]$RhinoVersion = "8",

    [switch]$IncludePdb,

    [switch]$Apply
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not $EasyBimHome) {
    $EasyBimHome = Join-Path $env:LOCALAPPDATA "CSWADI EasyBIM"
}

if (-not (Test-Path (Join-Path $EasyBimHome "EBAPI.dll"))) {
    throw "未找到 EasyBIM 安装目录: $EasyBimHome（缺少 EBAPI.dll）。请用 -EasyBimHome 指定。"
}

$source = Join-Path $root "bin\$Configuration\R$RhinoVersion"
$target = Join-Path $EasyBimHome "Plugins\RhinoInsideEasyBIM"
$resolverAssembly = "Rhino.Inside.dll"
if ($RhinoVersion -eq "7") {
    $resolverAssembly = "RhinoInside.dll"
}
$configSource = Join-Path $root "config\RhinoInsideEasyBIM.config"
$configTarget = Join-Path $EasyBimHome "PluginsConfig\RhinoInsideEasyBIM.config"

$files = @(
    "EasyBim.RhinoInside.Addin.dll",
    "EasyBim.RhinoInside.Commands.dll",
    "EasyBim.RhinoInside.Core.dll",
    "EasyBim.RhinoInside.Grasshopper.dll",
    "EasyBim.RhinoInside.GhEditor.dll",
    "EasyBim.RhinoInside.Viewport.dll",
    "EasyBim.RhinoInside.RhinoPlugin.rhp",
    $resolverAssembly
)

Write-Host "EasyBIM: $EasyBimHome"
Write-Host "源目录 : $source"
Write-Host "插件目录: $target"
Write-Host "插件配置: $configTarget"
Write-Host ""

$missing = @()
foreach ($file in $files) {
    $path = Join-Path $source $file
    if (Test-Path $path) {
        Write-Host "  [就绪] $file"
    }
    else {
        Write-Host "  [缺失] $file"
        $missing += $file
    }
}

if ($missing.Count -gt 0) {
    throw "构建输出不完整，请先运行 scripts\build.ps1。"
}

$pdbFiles = @()
if ($IncludePdb) {
    Write-Host ""
    Write-Host "调试符号 (-IncludePdb):"
    foreach ($file in $files) {
        $pdb = [System.IO.Path]::ChangeExtension($file, ".pdb")
        if (Test-Path (Join-Path $source $pdb)) {
            $pdbFiles += $pdb
            Write-Host "  [就绪] $pdb"
        }
        else {
            Write-Host "  [缺失] $pdb（不影响部署）"
        }
    }
}

if (-not $Apply) {
    Write-Host ""
    Write-Host "演练模式：未写入任何文件。加 -Apply 执行部署。"
    exit 0
}

New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach ($file in $files) {
    Copy-Item (Join-Path $source $file) (Join-Path $target $file) -Force
}
foreach ($pdb in $pdbFiles) {
    Copy-Item (Join-Path $source $pdb) (Join-Path $target $pdb) -Force
}

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $configTarget) | Out-Null
Copy-Item $configSource $configTarget -Force

Write-Host ""
Write-Host "部署完成。"
Write-Host "1. 重启 EasyBIM，切换到建筑等专业。"
Write-Host "2. 应出现 Rhino.Inside 选项卡。"
Write-Host "3. 若未出现，查看 $target\Plugins_Debug.log 和 %LOCALAPPDATA%\RhinoInsideEasyBIM\logs。"
