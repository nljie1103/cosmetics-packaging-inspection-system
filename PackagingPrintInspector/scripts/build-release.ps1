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
$Version = "0.4.1"
$ExeName = "PackagingPrintInspector.exe"
$PortableZip = Join-Path $PortableDir "PackagingPrintInspector-v$Version-win-x64-portable.zip"

function Write-Step([string]$Message) { Write-Host "[BUILD] $Message" -ForegroundColor Cyan }
function Fail([string]$Message) { throw $Message }

function Get-OnnxFilesToDepth([string]$Root, [int]$MaxDepth = 3) {
    if (-not (Test-Path -LiteralPath $Root -PathType Container)) { return @() }
    $result = New-Object System.Collections.Generic.List[System.IO.FileInfo]
    $queue = New-Object 'System.Collections.Generic.Queue[object]'
    $queue.Enqueue(@($Root, 0))
    while ($queue.Count -gt 0) {
        $item = $queue.Dequeue()
        $path = [string]$item[0]
        $depth = [int]$item[1]
        try {
            Get-ChildItem -LiteralPath $path -Filter *.onnx -File -ErrorAction Stop | ForEach-Object { $result.Add($_) }
            if ($depth -lt $MaxDepth) {
                Get-ChildItem -LiteralPath $path -Directory -ErrorAction Stop | ForEach-Object { $queue.Enqueue(@($_.FullName, $depth + 1)) }
            }
        } catch { }
    }
    return @($result)
}

function Test-ModelRoot([string]$Root) {
    if (-not (Test-Path -LiteralPath $Root -PathType Container)) { return $false }
    if (@(Get-ChildItem -LiteralPath $Root -Filter *.sln -File -ErrorAction SilentlyContinue).Count -gt 0) { return $false }
    if (Test-Path -LiteralPath (Join-Path $Root "src") -PathType Container) { return $false }

    $files = @(Get-OnnxFilesToDepth $Root 3)
    if ($files.Count -lt 2) { return $false }
    $det = $false; $rec = $false
    foreach ($file in $files) {
        $rootPrefix = $Root.TrimEnd('\') + '\'
        $p = if ($file.FullName.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase)) { $file.FullName.Substring($rootPrefix.Length).ToLowerInvariant() } else { $file.Name.ToLowerInvariant() }
        if ($p.Contains('det') -and -not $p.Contains('doc_ori') -and -not $p.Contains('layout')) { $det = $true }
        if ($p.Contains('rec') -and -not $p.Contains('textline_ori') -and -not $p.Contains('layout')) { $rec = $true }
    }
    return $det -and $rec
}

function Find-ModelRoot([string]$ExplicitRoot) {
    $candidates = New-Object System.Collections.Generic.List[string]
    function Add-Candidate([string]$Path) {
        if ([string]::IsNullOrWhiteSpace($Path)) { return }
        try {
            $full = [System.IO.Path]::GetFullPath($Path)
            if (-not $candidates.Contains($full)) { $candidates.Add($full) }
        } catch { }
    }

    Add-Candidate $ExplicitRoot
    Add-Candidate $env:COSMETICS_OCR_MODELS
    Add-Candidate (Join-Path $ProjectRoot "Models")

    $current = New-Object System.IO.DirectoryInfo($ProjectRoot)
    for ($level = 0; $level -lt 6 -and $null -ne $current; $level++) {
        Add-Candidate (Join-Path $current.FullName "Models")
        Add-Candidate (Join-Path $current.FullName "paddle-models-onnx")
        try {
            foreach ($child in $current.GetDirectories()) {
                if (Test-ModelRoot $child.FullName) { Add-Candidate $child.FullName }
            }
        } catch { }

        # Keep the parent traversal as a normal statement for Windows PowerShell 5.1 compatibility.
        $current = $current.Parent
    }

    foreach ($candidate in $candidates) {
        if (Test-ModelRoot $candidate) { return $candidate }
    }
    return $null
}

function Find-Iscc {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) { return $command.Source }

    $paths = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $paths.Add((Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"))
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $paths.Add((Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"))
    }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $paths.Add((Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"))
    }
    foreach ($path in $paths) { if (Test-Path -LiteralPath $path) { return $path } }
    return $null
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

$resolvedModelRoot = Find-ModelRoot $ModelRoot
if ([string]::IsNullOrWhiteSpace($resolvedModelRoot)) {
    Fail "A complete PP-OCRv6 Det + Rec model root was not found. Put the shared model folder beside the two application projects, set COSMETICS_OCR_MODELS, or run build-release.bat -ModelRoot 'D:\models'."
}
Write-Step "Model source: $resolvedModelRoot"

$msbuildModelArg = "/p:SharedModelsRoot=$resolvedModelRoot"

Write-Step "Restoring win-x64 self-contained dependencies..."
& dotnet restore $Project -r win-x64 /p:SelfContained=true $msbuildModelArg
if ($LASTEXITCODE -ne 0) { Fail "dotnet restore failed." }

Write-Step "Building Release..."
& dotnet build $Project -c Release -r win-x64 --self-contained true --no-restore $msbuildModelArg
if ($LASTEXITCODE -ne 0) { Fail "dotnet build failed." }

Write-Step "Publishing self-contained win-x64 application..."
if (Test-Path -LiteralPath $PublishDir) { Remove-Item -LiteralPath $PublishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null
& dotnet publish $Project -c Release -r win-x64 --self-contained true --no-restore -o $PublishDir /p:PublishSingleFile=false $msbuildModelArg
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish failed." }

$publishedExe = Join-Path $PublishDir $ExeName
if (-not (Test-Path -LiteralPath $publishedExe)) { Fail "Published EXE was not created: $publishedExe" }
if (-not (Test-ModelRoot (Join-Path $PublishDir "Models"))) { Fail "Published payload does not contain a complete Det + Rec model bundle under publish\Models." }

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
        & $iscc (Join-Path $ProjectRoot "installer\PackagingPrintInspector.iss")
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
Write-Host " Model source   : $resolvedModelRoot"
Write-Host "============================================================" -ForegroundColor Green
