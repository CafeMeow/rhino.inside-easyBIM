<#
.SYNOPSIS
    反射导出本机 EasyBIM 的真实 public API（EBAPI.dll / GuiDB.dll）。

.DESCRIPTION
    1. 构建 tools/EasyBim.ReflectionDump（net48 控制台，不引用 EBAPI/GuiDB）；
    2. 从 EasyBIM 安装目录反射 EBAPI.dll / GuiDB.dll；
    3. 输出 artifacts/api-dump/easybim-api-dump.json 与 easybim-api-dump.md。

    只需一条命令；不需要 EasyBIM 源码或 SDK 头文件。

.EXAMPLE
    .\scripts\dump-api.ps1

.EXAMPLE
    .\scripts\dump-api.ps1 -EasyBimHome "D:\Program Files\CSWADI EasyBIM"

.EXAMPLE
    .\scripts\dump-api.ps1 -AssemblyDir "D:\Program Files\CSWADI EasyBIM" -TypeFilter "EBAPI.Core.*"

.NOTES
    退出码：0 全部成功；2 有程序集/类型加载失败（失败项已写入输出文件）；1 参数或环境错误。
#>
param(
    [string]$EasyBimHome = $env:EasyBimHome,

    [string]$AssemblyDir,

    [string]$OutDir,

    [string]$TypeFilter = "*",

    [ValidateSet("LoadFrom", "ReflectionOnly")]
    [string]$Mode = "LoadFrom",

    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not $OutDir) {
    $OutDir = Join-Path $root "artifacts\api-dump"
}

$project = Join-Path $root "tools\EasyBim.ReflectionDump\EasyBim.ReflectionDump.csproj"

if (-not $NoBuild) {
    Write-Host "构建反射导出工具（$Configuration）..."
    & dotnet build $project -c $Configuration -p:Platform=x64 --nologo
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

$exe = Join-Path $root "bin\$Configuration\tools\EasyBim.ReflectionDump.exe"
if (-not (Test-Path $exe)) {
    throw "找不到 $exe。请去掉 -NoBuild 重新构建。"
}

$arguments = @("-OutDir", $OutDir, "-TypeFilter", $TypeFilter, "-Mode", $Mode)
if ($EasyBimHome) {
    $arguments += @("-EasyBimHome", $EasyBimHome)
}

if ($AssemblyDir) {
    $arguments += @("-AssemblyDir", $AssemblyDir)
}

Write-Host "运行: $exe $($arguments -join ' ')"
& $exe @arguments
$exitCode = $LASTEXITCODE

Write-Host ""
$jsonPath = Join-Path $OutDir "easybim-api-dump.json"
if (Test-Path $jsonPath) {
    Get-ChildItem $OutDir -File | Select-Object Name, Length | Format-Table -AutoSize
    Write-Host "JSON:     $jsonPath"
    Write-Host "Markdown: $(Join-Path $OutDir 'easybim-api-dump.md')"
    Write-Host "把 JSON 回传并按 docs/Windows-API-Dump.md 第 5 节对齐 API 清单。"
}

exit $exitCode
