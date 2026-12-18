param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [ValidateSet("7", "8")]
    [string]$RhinoVersion = "8",

    [string]$EasyBimHome = $env:EasyBimHome,

    [ValidateSet("Reference", "Stub")]
    [string]$EasyBimApiMode
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$arguments = @(
    "build",
    (Join-Path $root "RhinoInsideEasyBim.sln"),
    "-c", $Configuration,
    "-p:Platform=x64",
    "-p:RhinoVersion=$RhinoVersion"
)

if ($EasyBimHome) {
    $arguments += "-p:EasyBimHome=$EasyBimHome"
}

if ($EasyBimApiMode) {
    $arguments += "-p:EasyBimApiMode=$EasyBimApiMode"
}

Write-Host "dotnet $($arguments -join ' ')"
& dotnet @arguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$output = Join-Path $root "bin\$Configuration\R$RhinoVersion"
Write-Host ""
Write-Host "构建输出: $output"
Get-ChildItem $output -File | Select-Object Name, Length | Format-Table -AutoSize

if (-not (Test-Path (Join-Path $output "EBAPI.dll"))) {
    Write-Host "提示: 输出目录没有 EBAPI.dll 属正常现象（插件引用宿主程序集，不复制本地）。"
}

Write-Host "如果构建日志出现 EBAPI stub 警告，请检查 EasyBimHome 是否指向包含 EBAPI.dll 的 EasyBIM 安装目录。"
Write-Host ""
$harness = Join-Path $output "EasyBim.RhinoInside.GhHarness.exe"
$sample = Join-Path $root "samples\gh\minimal-box.ghx"
Write-Host "GH Player 自检（无 EasyBIM 宿主）："
Write-Host "  `"$harness`" --make-sample `"$sample`""
Write-Host "  `"$harness`" `"$sample`" --iterations 20"
