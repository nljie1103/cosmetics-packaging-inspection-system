param(
    [string]$TeacherRoot = "C:\Users\jack\Desktop\jiqixuexi\pdf",
    [switch]$DownloadOfficial
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ModelsRoot = Join-Path $ProjectRoot "Models"
New-Item -ItemType Directory -Force -Path $ModelsRoot | Out-Null

function Has-Onnx([string]$Path) {
    return (Test-Path $Path) -and @(Get-ChildItem -Path $Path -Filter *.onnx -File -Recurse -ErrorAction SilentlyContinue).Count -gt 0
}

function Copy-Candidate([string]$Name) {
    $candidate = Get-ChildItem -Path $TeacherRoot -Directory -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ieq $Name } |
        Where-Object { Has-Onnx $_.FullName } |
        Select-Object -First 1
    if ($null -eq $candidate) { return $false }

    $target = Join-Path $ModelsRoot $candidate.Name
    Write-Host "Copying $($candidate.FullName) -> $target" -ForegroundColor Cyan
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Copy-Item $candidate.FullName $target -Recurse -Force
    return $true
}

$copied = $false
if (Test-Path $TeacherRoot) {
    foreach ($name in @("PP-OCRv6_medium_det", "PP-OCRv6_medium_rec", "det-medium", "rec-medium")) {
        if (Copy-Candidate $name) { $copied = $true }
    }

    $paddleRoot = Join-Path $TeacherRoot "paddle-models-onnx"
    if ((-not $copied) -and (Has-Onnx $paddleRoot)) {
        $target = Join-Path $ModelsRoot "paddle-models-onnx"
        Write-Host "Copying $paddleRoot -> $target" -ForegroundColor Cyan
        if (Test-Path $target) { Remove-Item $target -Recurse -Force }
        Copy-Item $paddleRoot $target -Recurse -Force
        $copied = $true
    }
}

if ($DownloadOfficial) {
    $pairs = @(
        @("PP-OCRv6_medium_det", "https://huggingface.co/PaddlePaddle/PP-OCRv6_medium_det_onnx/resolve/main"),
        @("PP-OCRv6_medium_rec", "https://huggingface.co/PaddlePaddle/PP-OCRv6_medium_rec_onnx/resolve/main")
    )

    foreach ($pair in $pairs) {
        $name = $pair[0]
        $base = $pair[1]
        $dest = Join-Path $ModelsRoot $name
        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        foreach ($file in @("inference.onnx", "inference.yml")) {
            $target = Join-Path $dest $file
            if (-not (Test-Path $target)) {
                Write-Host "Downloading $name/$file ..." -ForegroundColor Cyan
                Invoke-WebRequest -Uri "$base/$file?download=true" -OutFile $target -UseBasicParsing
            }
        }
    }
    $copied = $true
}

$onnx = @(Get-ChildItem -Path $ModelsRoot -Filter *.onnx -File -Recurse -ErrorAction SilentlyContinue)
Write-Host ""
if ($onnx.Count -ge 2) {
    Write-Host "Ready. Found $($onnx.Count) ONNX files in Models:" -ForegroundColor Green
    $onnx | ForEach-Object { Write-Host "  $($_.FullName)" }
} else {
    Write-Warning "未找到完整 Det + Rec ONNX 模型。请确认老师的模型目录，或重新运行并添加 -DownloadOfficial。"
    exit 2
}
