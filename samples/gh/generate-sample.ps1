param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [ValidateSet("7", "8")]
    [string]$RhinoVersion = "8"
)

# 用 Rhino/GH 自身 API 生成最小示例定义：Number Slider -> Construct Box -> Geometry。
# 必须在 Windows + 已安装 Rhino 的机器上运行（.ghx 由 GH_DocumentIO 序列化，不能离线手写）。

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$harness = Join-Path $root "bin\$Configuration\R$RhinoVersion\EasyBim.RhinoInside.GhHarness.exe"
$output = Join-Path $PSScriptRoot "minimal-box.ghx"

if (-not (Test-Path $harness)) {
    throw "未找到 $harness。请先运行 scripts\build.ps1 -Configuration $Configuration -RhinoVersion $RhinoVersion"
}

& $harness --make-sample $output
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "示例定义已生成: $output"
Write-Host "自检: $harness `"$output`" --iterations 20"
