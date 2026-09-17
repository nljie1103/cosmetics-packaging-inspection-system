param(
    [string]$TeacherRoot = "C:\Users\jack\Desktop\jiqixuexi\pdf",
    [switch]$StrictModels
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ProjectFile = Join-Path $ProjectRoot "src\PdfTemplateManager\PdfTemplateManager.csproj"
$ModelsRoot = Join-Path $ProjectRoot "Models"
$SamplesRoot = Join-Path $ProjectRoot "samples"

$failed = $false
function Pass([string]$Message) { Write-Host "[OK]   $Message" -ForegroundColor Green }
function Warn([string]$Message) { Write-Host "[WARN] $Message" -ForegroundColor Yellow }
function Fail([string]$Message) { Write-Host "[FAIL] $Message" -ForegroundColor Red; $script:failed = $true }

Write-Host "PdfTemplateManager environment check" -ForegroundColor Cyan
Write-Host "Project: $ProjectRoot"
Write-Host ""

if (-not (Test-Path $ProjectFile)) { Fail "Project file missing: $ProjectFile" }
else { Pass "Project file exists" }

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    Fail ".NET SDK command 'dotnet' was not found"
} else {
    $sdks = @(dotnet --list-sdks 2>$null)
    if ($sdks | Where-Object { $_ -match '^10\.' }) { Pass ".NET 10 SDK found" }
    else { Fail ".NET 10 SDK not found. Installed SDKs: $($sdks -join '; ')" }
}

$onnx = @()
if (Test-Path $ModelsRoot) {
    $onnx = @(Get-ChildItem -Path $ModelsRoot -Filter *.onnx -File -Recurse -ErrorAction SilentlyContinue)
}
if ($onnx.Count -ge 2) {
    Pass "Project Models contains $($onnx.Count) ONNX file(s)"
    $onnx | ForEach-Object { Write-Host "       $($_.FullName)" }
} elseif ($StrictModels) {
    Fail "Project Models does not contain Det + Rec ONNX models"
} else {
    Warn "Project Models does not yet contain Det + Rec ONNX models"
}

if (Test-Path $TeacherRoot) {
    $teacherOnnx = @(Get-ChildItem -Path $TeacherRoot -Filter *.onnx -File -Recurse -ErrorAction SilentlyContinue)
    if ($teacherOnnx.Count -ge 2) { Pass "Teacher resource root contains $($teacherOnnx.Count) ONNX file(s)" }
    else { Warn "Teacher root exists but fewer than 2 ONNX files were found" }
} else {
    Warn "Teacher root not found on this machine: $TeacherRoot"
}

$pdfs = @()
if (Test-Path $SamplesRoot) { $pdfs = @(Get-ChildItem -Path $SamplesRoot -Filter *.pdf -File -ErrorAction SilentlyContinue) }
if ($pdfs.Count -gt 0) { Pass "Found $($pdfs.Count) sample PDF(s)" }
else { Warn "No sample PDF found under samples" }

Write-Host ""
if ($failed) {
    Write-Host "Environment check FAILED." -ForegroundColor Red
    exit 1
}
Write-Host "Environment check PASSED." -ForegroundColor Green
exit 0
