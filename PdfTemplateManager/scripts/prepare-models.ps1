param(
    [string]$TeacherRoot = "",
    [switch]$DownloadOfficial
)

# Keep this file ASCII-only so Windows PowerShell 5.1 can parse it reliably
# even when the system ANSI code page is not UTF-8.
$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ModelsRoot = Join-Path $ProjectRoot "Models"
New-Item -ItemType Directory -Force -Path $ModelsRoot | Out-Null

function Write-Step([string]$Message) {
    Write-Host "[MODEL] $Message" -ForegroundColor Cyan
}

function Get-OnnxFiles([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    return @(Get-ChildItem -LiteralPath $Path -Filter *.onnx -File -Recurse -ErrorAction SilentlyContinue)
}

function Has-Onnx([string]$Path) {
    return (Get-OnnxFiles $Path).Count -gt 0
}

function Has-DetAndRec([string]$Path) {
    $files = @(Get-OnnxFiles $Path)
    if ($files.Count -lt 2) { return $false }

    $det = $files | Where-Object {
        $p = $_.FullName.ToLowerInvariant()
        $p.Contains("det") -and -not $p.Contains("doc_ori") -and -not $p.Contains("textline_ori") -and -not $p.Contains("layout")
    }
    $rec = $files | Where-Object {
        $p = $_.FullName.ToLowerInvariant()
        $p.Contains("rec") -and -not $p.Contains("doc_ori") -and -not $p.Contains("textline_ori") -and -not $p.Contains("layout")
    }
    return @($det).Count -gt 0 -and @($rec).Count -gt 0
}

function Copy-DirectoryFresh([string]$Source, [string]$Destination) {
    Write-Step "Copying '$Source' -> '$Destination'"
    if (Test-Path -LiteralPath $Destination) {
        Remove-Item -LiteralPath $Destination -Recurse -Force
    }
    Copy-Item -LiteralPath $Source -Destination $Destination -Recurse -Force
}

function Copy-NamedCandidate([string]$Root, [string]$Name) {
    if (-not (Test-Path -LiteralPath $Root)) { return $false }

    $candidate = Get-ChildItem -LiteralPath $Root -Directory -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ieq $Name } |
        Where-Object { Has-Onnx $_.FullName } |
        Select-Object -First 1

    if ($null -eq $candidate) { return $false }

    $target = Join-Path $ModelsRoot $candidate.Name
    Copy-DirectoryFresh $candidate.FullName $target
    return $true
}

function Add-CandidateRoot([System.Collections.Generic.List[string]]$List, [string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { return }
    try {
        $full = [System.IO.Path]::GetFullPath($Path)
        if (-not $List.Contains($full)) { $List.Add($full) }
    } catch {
        # Ignore malformed optional paths.
    }
}

$candidateRoots = New-Object 'System.Collections.Generic.List[string]'
Add-CandidateRoot $candidateRoots $TeacherRoot
if ($env:PTM_TEACHER_ROOT) { Add-CandidateRoot $candidateRoots $env:PTM_TEACHER_ROOT }
if ($env:USERPROFILE) {
    Add-CandidateRoot $candidateRoots (Join-Path $env:USERPROFILE "Desktop\jiqixuexi\pdf")
}
# Useful when the project itself is C:\Users\jack\Desktop\PdfTemplateManager.
$projectParent = Split-Path -Parent $ProjectRoot
Add-CandidateRoot $candidateRoots (Join-Path $projectParent "jiqixuexi\pdf")
Add-CandidateRoot $candidateRoots $ProjectRoot

Write-Step "Project root: $ProjectRoot"
Write-Step "Model destination: $ModelsRoot"
Write-Step "Candidate resource roots:"
foreach ($root in $candidateRoots) {
    $exists = Test-Path -LiteralPath $root
    Write-Host "        $root (exists=$exists)"
}

# If the project already contains a usable Det + Rec pair, keep it.
if (Has-DetAndRec $ModelsRoot) {
    Write-Step "Existing project Models folder already contains Det + Rec ONNX files."
} else {
    foreach ($root in $candidateRoots) {
        if (-not (Test-Path -LiteralPath $root)) { continue }

        Write-Step "Scanning resource root: $root"

        # Prefer the teacher's deployment bundle when present.
        $paddleRoots = @(Get-ChildItem -LiteralPath $root -Directory -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -ieq "paddle-models-onnx" } |
            Where-Object { Has-DetAndRec $_.FullName })

        if ($paddleRoots.Count -gt 0) {
            $src = $paddleRoots[0].FullName
            $dst = Join-Path $ModelsRoot "paddle-models-onnx"
            Copy-DirectoryFresh $src $dst
        } else {
            foreach ($name in @("PP-OCRv6_medium_det", "PP-OCRv6_medium_rec", "det-medium", "rec-medium")) {
                [void](Copy-NamedCandidate $root $name)
            }
        }

        if (Has-DetAndRec $ModelsRoot) { break }
    }
}

if ($DownloadOfficial -and -not (Has-DetAndRec $ModelsRoot)) {
    $pairs = @(
        @("PP-OCRv6_medium_det", "https://huggingface.co/PaddlePaddle/PP-OCRv6_medium_det_onnx/resolve/main"),
        @("PP-OCRv6_medium_rec", "https://huggingface.co/PaddlePaddle/PP-OCRv6_medium_rec_onnx/resolve/main")
    )

    foreach ($pair in $pairs) {
        $name = $pair[0]
        $base = $pair[1]
        $dest = Join-Path $ModelsRoot $name
        New-Item -ItemType Directory -Force -Path $dest | Out-Null

        foreach ($file in @("inference.onnx", "inference.yml", "inference.json")) {
            $target = Join-Path $dest $file
            if (-not (Test-Path -LiteralPath $target)) {
                Write-Step "Downloading $name/$file ..."
                Invoke-WebRequest -Uri "$base/$file?download=true" -OutFile $target -UseBasicParsing
            }
        }
    }
}

$onnx = @(Get-OnnxFiles $ModelsRoot)
Write-Host ""
if ($onnx.Count -ge 2 -and (Has-DetAndRec $ModelsRoot)) {
    Write-Host "[OK] Det + Rec ONNX payload is ready. Found $($onnx.Count) ONNX file(s):" -ForegroundColor Green
    $onnx | ForEach-Object { Write-Host "     $($_.FullName)" }
    exit 0
}

Write-Host "[ERROR] A complete PP-OCRv6 Det + Rec ONNX pair was not found." -ForegroundColor Red
Write-Host "        Expected resource root (default):"
if ($env:USERPROFILE) {
    Write-Host "        $(Join-Path $env:USERPROFILE 'Desktop\jiqixuexi\pdf')"
}
Write-Host ""
Write-Host "        You can also run:"
Write-Host "        powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1 -TeacherRoot 'D:\your\resource\folder'"
Write-Host ""
Write-Host "        Or download the official public models:"
Write-Host "        powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1 -DownloadOfficial"
exit 2
