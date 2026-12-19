<#
.SYNOPSIS
    生成「选择集批量写参数」工作流 .ghx。

.DESCRIPTION
    需要：
      1. Windows + Rhino 8；
      2. EasyBim.RhinoInside.Grasshopper.EasyBim.gha 与依赖 DLL 已放入
         %APPDATA%\Grasshopper\Libraries；
      3. EasyBim.RhinoInside.RhinoPlugin.rhp 已由 scripts/deploy.ps1 安装并被 Rhino 加载
         （提供 EasyBimBuildGhWorkflowTemplate 命令）。
    插件是 net48，Rhino 8 需以 /netfx 模式启动；脚本通过 /runscript 调用该命令，生成 .ghx 后退出。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build-workflow.ps1
#>
param(
    [string]$RhinoExe = "C:\Program Files\Rhino 8\System\Rhino.exe",
    [string]$Output = (Join-Path $PSScriptRoot "selection-batch-parameter.ghx")
)

$ErrorActionPreference = "Stop"

$template = "selection-batch-parameter"

if (-not (Test-Path -LiteralPath $RhinoExe)) {
    throw "找不到 Rhino：$RhinoExe。请用 -RhinoExe 指定 Rhino.exe。"
}

$ghaLibrary = Join-Path $env:APPDATA "Grasshopper\Libraries\EasyBim.RhinoInside.Grasshopper.EasyBim.gha"
if (-not (Test-Path -LiteralPath $ghaLibrary)) {
    Write-Warning "未在 $ghaLibrary 找到 EasyBIM .gha。请先安装 .gha 与依赖 DLL，否则生成会失败。"
}

$outputDirectory = Split-Path -Parent $Output
if ($outputDirectory -and -not (Test-Path -LiteralPath $outputDirectory)) {
    New-Item -ItemType Directory -Path $outputDirectory | Out-Null
}

$script = "_-EasyBimBuildGhWorkflowTemplate `"$template`" `"$Output`" _Enter"
Write-Host "启动 Rhino 生成工作流：$Output"
Start-Process -FilePath $RhinoExe -ArgumentList @("/nosplash", "/netfx", "/runscript=$script") -Wait

if (-not (Test-Path -LiteralPath $Output)) {
    throw "生成失败：未找到 $Output。请查看 Rhino 命令行输出；常见原因是 .gha 未加载、插件未加载或模板名不对。"
}

Write-Host "已生成：$Output"
Write-Host "把该 .ghx 与同目录 workflow.json 放到 %LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows\$template\，"
Write-Host "然后在 EasyBIM 的 Ribbon 中点击「GH 工作流」即可看到。"
