<#
.SYNOPSIS
    把 samples/gh/workflows 下的工作流模板打包成 zip。

.DESCRIPTION
    逐个检查每个工作流目录的 workflow.json（name / version / inputs），
    可选提示缺失的 .ghx（.ghx 必须在装有 Rhino 的 Windows 上由 build-workflow.ps1 生成），
    然后打包为 zip 并输出 SHA256。

.PARAMETER Source
    工作流模板根目录，默认 ..\samples\gh\workflows。

.PARAMETER Output
    输出 zip 路径，默认 ..\dist\easybim-workflows.zip。

.PARAMETER RequireGhx
    加上该开关时，缺少 .ghx 视为失败（发布前在 Windows 上使用）。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1 -RequireGhx -Output .\dist\easybim-workflows-1.0.0.zip
#>
param(
    [string]$Source = (Join-Path $PSScriptRoot "..\samples\gh\workflows"),
    [string]$Output = (Join-Path $PSScriptRoot "..\dist\easybim-workflows.zip"),
    [switch]$RequireGhx
)

$ErrorActionPreference = "Stop"

$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$outputPath = [System.IO.Path]::GetFullPath($Output)
$outputDirectory = Split-Path -Parent $outputPath
if ($outputDirectory -and -not (Test-Path -LiteralPath $outputDirectory)) {
    New-Item -ItemType Directory -Path $outputDirectory | Out-Null
}

$manifests = Get-ChildItem -LiteralPath $sourcePath -Filter "workflow.json" -Recurse -File
if ($manifests.Count -eq 0) {
    throw "在 $sourcePath 下没有找到 workflow.json。请确认工作流模板目录。"
}

$issues = 0
$summary = @()

Write-Host "扫描工作流模板：$sourcePath"
foreach ($manifest in $manifests) {
    $folder = Split-Path -Parent $manifest.FullName
    $folderName = Split-Path -Leaf $folder

    try {
        $json = Get-Content -LiteralPath $manifest.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    catch {
        Write-Warning "[$folderName] workflow.json 解析失败：$($_.Exception.Message)"
        $issues++
        continue
    }

    $name = if ($json.name) { $json.name } else { $folderName }
    $version = if ($json.version) { $json.version } else { "" }
    if (-not $version) {
        Write-Warning "[$folderName] 缺少 version 字段；建议按语义化版本补齐（例如 1.0.0）。"
        $issues++
    }

    $inputCount = 0
    if ($json.inputs) { $inputCount = @($json.inputs).Count }

    $ghx = Get-ChildItem -LiteralPath $folder -Filter "*.ghx" -File
    if (-not $ghx -or $ghx.Count -eq 0) {
        $message = "[$folderName] 没有 .ghx；需要在 Windows + Rhino 上运行 build-workflow.ps1 生成。"
        if ($RequireGhx) {
            Write-Warning $message
            $issues++
        }
        else {
            Write-Host $message
        }
    }
    else {
        Write-Host ("[{0}] {1} v{2}：输入 {3} 个，.ghx {4} 个" -f $folderName, $name, $version, $inputCount, $ghx.Count)
    }

    $summary += [pscustomobject]@{
        Folder  = $folderName
        Name    = $name
        Version = $version
        Inputs  = $inputCount
        Ghx     = $ghx.Count
    }
}

if ($issues -gt 0 -and $RequireGhx) {
    throw "工作流模板检查未通过（$issues 处问题）。修复后重试。"
}

if (Test-Path -LiteralPath $outputPath) {
    Remove-Item -LiteralPath $outputPath -Force
}

Compress-Archive -Path (Join-Path $sourcePath "*") -DestinationPath $outputPath -CompressionLevel Optimal
$hash = Get-FileHash -LiteralPath $outputPath -Algorithm SHA256
$size = (Get-Item -LiteralPath $outputPath).Length

Write-Host ""
Write-Host "已打包：$outputPath"
Write-Host ("大小：{0} 字节" -f $size)
Write-Host "SHA256：$($hash.Hash)"
Write-Host ""
$summary | Format-Table -AutoSize
