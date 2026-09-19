param(
    [string]$ModelRoot = "",
    [switch]$SkipInstaller,
    [switch]$SkipPrerequisites
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $ProjectRoot "src\PackagingPrintInspector\PackagingPrintInspector.csproj"
$PublishDir = Join-Path $ProjectRoot "publish"
$ReleaseRoot = Join-Path $ProjectRoot "release"
$PortableDir = Join-Path $ReleaseRoot "portable"
$InstallerDir = Join-Path $ReleaseRoot "installer"
$Version = "0.4.7"
$ExeName = "PackagingPrintInspector.exe"
$PortableZip = Join-Path $PortableDir "PackagingPrintInspector-v$Version-win-x64-portable.zip"

function Write-Step([string]$Message) { Write-Host "[BUILD] $Message" -ForegroundColor Cyan }
function Fail([string]$Message) { throw $Message }

function Resolve-ModelBundle([string]$Candidate) {
    if ([string]::IsNullOrWhiteSpace($Candidate)) { return $null }
    try { $root = [System.IO.Path]::GetFullPath($Candidate) } catch { return $null }
    if (-not (Test-Path -LiteralPath $root -PathType Container)) { return $null }

    # Accept a bundle root, a wrapper containing paddle-models-onnx, or either model folder itself.
    $rootsToTry = New-Object System.Collections.Generic.List[string]
    $rootsToTry.Add($root)
    $nested = Join-Path $root "paddle-models-onnx"
    if (Test-Path -LiteralPath $nested -PathType Container) { $rootsToTry.Add($nested) }

    $leaf = Split-Path -Leaf $root
    if ($leaf -match '(?i)det|rec') {
        $parent = Split-Path -Parent $root
        if (-not [string]::IsNullOrWhiteSpace($parent)) { $rootsToTry.Add($parent) }
    }

    foreach ($bundleRoot in $rootsToTry) {
        if (-not (Test-Path -LiteralPath $bundleRoot -PathType Container)) { continue }
        $detDir = $null
        $recDir = $null
        try {
            foreach ($child in (Get-ChildItem -LiteralPath $bundleRoot -Directory -ErrorAction Stop)) {
                $onnx = Join-Path $child.FullName "inference.onnx"
                if (-not (Test-Path -LiteralPath $onnx -PathType Leaf)) { continue }
                $name = $child.Name.ToLowerInvariant()
                if ($null -eq $detDir -and $name.Contains('det') -and -not $name.Contains('doc_ori') -and -not $name.Contains('layout')) { $detDir = $child.FullName; continue }
                if ($null -eq $recDir -and $name.Contains('rec') -and -not $name.Contains('textline_ori') -and -not $name.Contains('layout')) { $recDir = $child.FullName; continue }
            }
        } catch { continue }

        if ($null -ne $detDir -and $null -ne $recDir) {
            return [PSCustomObject]@{
                Root   = $bundleRoot
                DetDir = $detDir
                RecDir = $recDir
            }
        }
    }
    return $null
}

function Find-ModelBundle([string]$ExplicitRoot) {
    $candidates = New-Object System.Collections.Generic.List[string]
    function Add-Candidate([string]$Path) {
        if ([string]::IsNullOrWhiteSpace($Path)) { return }
        try {
            $full = [System.IO.Path]::GetFullPath($Path)
            if (-not $candidates.Contains($full)) { $candidates.Add($full) }
        } catch { }
    }

    # Explicit override and environment variable always win.
    Add-Candidate $ExplicitRoot
    Add-Candidate $env:COSMETICS_OCR_MODELS

    # App-local development/published convention.
    Add-Candidate (Join-Path $ProjectRoot "Models")
    Add-Candidate (Join-Path $ProjectRoot "paddle-models-onnx")

    # Walk upward. At every level, test conventional ASCII names and every
    # immediate child directory. Resolve-ModelBundle is intentionally strict:
    # a candidate is accepted only when Det + Rec model folders are immediate
    # children and each contains inference.onnx. This finds a workspace-level
    # shared model directory regardless of its localized folder name, without
    # recursively misclassifying historical project folders.
    $current = New-Object System.IO.DirectoryInfo($ProjectRoot)
    for ($level = 0; $level -lt 8 -and $null -ne $current; $level++) {
        Add-Candidate (Join-Path $current.FullName "Models")
        Add-Candidate (Join-Path $current.FullName "paddle-models-onnx")
        try {
            foreach ($child in (Get-ChildItem -LiteralPath $current.FullName -Directory -ErrorAction Stop)) {
                Add-Candidate $child.FullName
            }
        } catch { }
        $current = $current.Parent
    }

    foreach ($candidate in $candidates) {
        $bundle = Resolve-ModelBundle $candidate
        if ($null -ne $bundle) { return $bundle }
    }
    return $null
}

function Test-PublishedModelBundle([string]$ModelsRoot) {
    if (-not (Test-Path -LiteralPath $ModelsRoot -PathType Container)) { return $false }
    $det = Join-Path $ModelsRoot "det-medium\inference.onnx"
    $rec = Join-Path $ModelsRoot "rec-medium\inference.onnx"
    return (Test-Path -LiteralPath $det -PathType Leaf) -and (Test-Path -LiteralPath $rec -PathType Leaf)
}

function Find-Iscc {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) { return $command.Source }

    $paths = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) { $paths.Add((Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe")) }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) { $paths.Add((Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")) }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) { $paths.Add((Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")) }
    foreach ($path in $paths) { if (Test-Path -LiteralPath $path) { return $path } }
    return $null
}

function Prepare-InnoLanguage([string]$IsccPath) {
    # Inno Setup 6 installs only its built-in English message file by default on some distributions.
    # Prefer a compiler-provided Simplified Chinese translation when available. Otherwise cache the
    # maintained translation inside this project. Failure to obtain it must never block installer creation;
    # the .iss script will simply build an English-only installer.
    try {
        if (-not [string]::IsNullOrWhiteSpace($IsccPath)) {
            $compilerDir = Split-Path -Parent $IsccPath
            $compilerChinese = Join-Path $compilerDir "Languages\ChineseSimplified.isl"
            if (Test-Path -LiteralPath $compilerChinese -PathType Leaf) {
                Write-Step "Using Inno Setup Simplified Chinese language file: $compilerChinese"
                return $compilerChinese
            }
        }

        $languageDir = Join-Path $ProjectRoot "installer\languages"
        $cachedChinese = Join-Path $languageDir "ChineseSimplified.isl"
        if (Test-Path -LiteralPath $cachedChinese -PathType Leaf) {
            if ((Get-Item -LiteralPath $cachedChinese).Length -gt 5000) {
                Write-Step "Using cached Simplified Chinese installer language file: $cachedChinese"
                return $cachedChinese
            }
            Remove-Item -LiteralPath $cachedChinese -Force -ErrorAction SilentlyContinue
        }

        if ($SkipPrerequisites) { return $null }

        Write-Step "Inno Setup Chinese language file is not installed; downloading a project-local copy..."
        New-Item -ItemType Directory -Force -Path $languageDir | Out-Null
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $languageUrl = "https://raw.githubusercontent.com/kira-96/Inno-Setup-Chinese-Simplified-Translation/main/ChineseSimplified.isl"
        Invoke-WebRequest -UseBasicParsing -Uri $languageUrl -OutFile $cachedChinese
        if ((Get-Item -LiteralPath $cachedChinese).Length -le 5000) {
            Remove-Item -LiteralPath $cachedChinese -Force -ErrorAction SilentlyContinue
            Write-Warning "The downloaded Chinese language file looked invalid. Installer will fall back to English."
            return $null
        }
        Write-Step "Simplified Chinese installer language file cached: $cachedChinese"
        return $cachedChinese
    } catch {
        Write-Warning "Could not prepare Simplified Chinese installer language: $($_.Exception.Message). Installer will fall back to English."
        return $null
    }
}

function Prepare-VcRuntime {
    $dependencyDir = Join-Path $ProjectRoot "installer\dependencies"
    $target = Join-Path $dependencyDir "VC_redist.x64.exe"
    if (Test-Path -LiteralPath $target) { return $target }
    if ($SkipPrerequisites) { return $null }

    try {
        Write-Step "Downloading Microsoft Visual C++ 2015-2022 x64 Redistributable for the installer..."
        New-Item -ItemType Directory -Force -Path $dependencyDir | Out-Null
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri "https://aka.ms/vs/17/release/vc_redist.x64.exe" -OutFile $target
        if ((Get-Item -LiteralPath $target).Length -lt 1000000) {
            Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue
            Write-Warning "Downloaded VC++ redistributable looked invalid; installer will be built without bundling it."
            return $null
        }
        return $target
    } catch {
        Write-Warning "Could not download VC++ redistributable: $($_.Exception.Message). The installer can still be built; most Windows systems already have it."
        Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue
        return $null
    }
}

Write-Host "============================================================"
Write-Host " PackagingPrintInspector - Release System v$Version"
Write-Host "============================================================"

if ($null -eq (Get-Command dotnet -ErrorAction SilentlyContinue)) { Fail ".NET SDK was not found in PATH." }
$sdkLines = & dotnet --list-sdks
if (-not ($sdkLines | Where-Object { $_ -match '^10\.' })) { Fail ".NET 10 SDK is required." }

$modelBundle = Find-ModelBundle $ModelRoot
if ($null -eq $modelBundle) {
    Fail "A complete PP-OCRv6 Det + Rec bundle was not found. Expected two immediate model folders containing inference.onnx. Keep the shared model bundle at the workspace root, set COSMETICS_OCR_MODELS, or pass -ModelRoot."
}
Write-Step "Model bundle : $($modelBundle.Root)"
Write-Step "Det model    : $($modelBundle.DetDir)"
Write-Step "Rec model    : $($modelBundle.RecDir)"

$msbuildModelArgs = @(
    "/p:SharedDetModelDir=$($modelBundle.DetDir)",
    "/p:SharedRecModelDir=$($modelBundle.RecDir)"
)

Write-Step "Cleaning stale obj/bin state..."
$projectDir = Split-Path -Parent $Project
foreach ($stale in @((Join-Path $projectDir "obj"), (Join-Path $projectDir "bin"))) {
    if (Test-Path -LiteralPath $stale) { Remove-Item -LiteralPath $stale -Recurse -Force }
}

Write-Step "Restoring win-x64 self-contained dependencies..."
& dotnet restore $Project -r win-x64 /p:SelfContained=true @msbuildModelArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet restore failed." }

Write-Step "Building Release..."
& dotnet build $Project -c Release -r win-x64 --self-contained true --no-restore @msbuildModelArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet build failed." }

Write-Step "Publishing self-contained win-x64 application..."
if (Test-Path -LiteralPath $PublishDir) { Remove-Item -LiteralPath $PublishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null
& dotnet publish $Project -c Release -r win-x64 --self-contained true --no-restore -o $PublishDir /p:PublishSingleFile=false @msbuildModelArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish failed." }

$publishedExe = Join-Path $PublishDir $ExeName
if (-not (Test-Path -LiteralPath $publishedExe)) { Fail "Published EXE was not created: $publishedExe" }
if (-not (Test-PublishedModelBundle (Join-Path $PublishDir "Models"))) { Fail "Published payload does not contain normalized Det + Rec models under publish\Models\det-medium and rec-medium." }

Write-Step "Creating portable ZIP..."
New-Item -ItemType Directory -Force -Path $PortableDir | Out-Null
if (Test-Path -LiteralPath $PortableZip) { Remove-Item -LiteralPath $PortableZip -Force }
Compress-Archive -Path (Join-Path $PublishDir '*') -DestinationPath $PortableZip -CompressionLevel Optimal

$installerPath = Join-Path $InstallerDir "PackagingPrintInspector-Setup-v$Version-x64.exe"
if (-not $SkipInstaller) {
    $vcRuntime = Prepare-VcRuntime
    if ($null -ne $vcRuntime) { Write-Step "Installer prerequisite ready: $vcRuntime" }

    $iscc = Find-Iscc
    if ([string]::IsNullOrWhiteSpace($iscc)) {
        Write-Warning "Inno Setup 6 was not found. Portable build is complete, but installer creation was skipped. Run setup-build-tools.bat once, then build again."
    } else {
        Write-Step "Building Windows installer with Inno Setup..."
        New-Item -ItemType Directory -Force -Path $InstallerDir | Out-Null
        $issFile = Join-Path $ProjectRoot "installer\PackagingPrintInspector.iss"
        $chineseLanguageFile = Prepare-InnoLanguage $iscc
        if ($null -ne $chineseLanguageFile) {
            # ISCC -d emulates a public #define. Keep the quotes inside the argument so ISPP gets a string value.
            $languageDefine = '-dChineseLanguageFile="' + $chineseLanguageFile + '"'
            & $iscc $languageDefine $issFile
        } else {
            Write-Step "Simplified Chinese installer language unavailable; building with built-in English messages."
            & $iscc $issFile
        }
        if ($LASTEXITCODE -ne 0) { Fail "Inno Setup compilation failed." }
        if (-not (Test-Path -LiteralPath $installerPath)) { Fail "Installer compiler finished but the expected setup file was not found: $installerPath" }
    }
}

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " BUILD SUCCESS" -ForegroundColor Green
Write-Host " Publish folder : $PublishDir"
Write-Host " Portable ZIP   : $PortableZip"
if (Test-Path -LiteralPath $installerPath) { Write-Host " Installer      : $installerPath" }
Write-Host " Model bundle   : $($modelBundle.Root)"
Write-Host "============================================================" -ForegroundColor Green
