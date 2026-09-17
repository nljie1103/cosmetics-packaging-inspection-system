@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

rem Keep this batch file ASCII-only for reliable Windows cmd/PowerShell 5.1 behavior.
echo ============================================================
echo  PdfTemplateManager - .NET 10 Release Builder v0.1.3
echo ============================================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] dotnet not found. Install .NET 10 SDK first.
  pause
  exit /b 1
)

dotnet --list-sdks | findstr /R /B "10\." >nul
if errorlevel 1 (
  echo [ERROR] .NET 10 SDK was not found.
  dotnet --list-sdks
  pause
  exit /b 1
)

echo [0/5] Preparing local PP-OCRv6 models...
set /a MODEL_COUNT=0
for /r "Models" %%F in (*.onnx) do set /a MODEL_COUNT+=1
if !MODEL_COUNT! LSS 2 (
  powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "scripts\prepare-models.ps1"
  if errorlevel 2 (
    echo.
    echo [ERROR] PP-OCRv6 Det + Rec ONNX models are missing.
    echo.
    echo         Default teacher resource folder:
    echo         %USERPROFILE%\Desktop\jiqixuexi\pdf
    echo.
    echo         If your resources are elsewhere, run:
    echo         powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1 -TeacherRoot "D:\your\resource\folder"
    echo.
    echo         Or download the official public models:
    echo         powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1 -DownloadOfficial
    pause
    exit /b 2
  )
)

set /a MODEL_COUNT=0
for /r "Models" %%F in (*.onnx) do set /a MODEL_COUNT+=1
if !MODEL_COUNT! LSS 2 (
  echo [ERROR] Model preparation finished but fewer than 2 ONNX files exist in Models.
  pause
  exit /b 2
)
echo       Found !MODEL_COUNT! ONNX model file(s).

echo [1/5] Restore...
dotnet restore "src\PdfTemplateManager\PdfTemplateManager.csproj"
if errorlevel 1 goto :fail

echo [2/5] Release build...
dotnet build "src\PdfTemplateManager\PdfTemplateManager.csproj" -c Release --no-restore
if errorlevel 1 goto :fail

echo [3/5] Self-contained win-x64 publish...
if exist "publish" rmdir /s /q "publish"
mkdir "publish"
dotnet publish "src\PdfTemplateManager\PdfTemplateManager.csproj" -c Release -r win-x64 --self-contained true --no-restore -o "publish" /p:PublishSingleFile=false
if errorlevel 1 goto :fail

if not exist "publish\PdfTemplateManager.exe" (
  echo [ERROR] Publish finished but PdfTemplateManager.exe was not found.
  goto :fail
)

set /a PUBLISHED_MODEL_COUNT=0
if exist "publish\Models" (
  for /r "publish\Models" %%F in (*.onnx) do set /a PUBLISHED_MODEL_COUNT+=1
)
if !PUBLISHED_MODEL_COUNT! LSS 2 (
  echo [ERROR] Published EXE exists, but Det + Rec model files were not copied into publish\Models.
  goto :fail
)
echo       Published models: !PUBLISHED_MODEL_COUNT!

echo [4/5] Verify publish payload...
if not exist "publish\PdfTemplateManager.exe" goto :fail
if not exist "publish\Models" goto :fail
echo       EXE and model payload present.

echo [5/5] Inno Setup installer...
set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if defined ISCC (
  "%ISCC%" "installer\PdfTemplateManager.iss"
  if errorlevel 1 goto :fail
) else (
  echo [WARN] Inno Setup compiler not found. EXE publish is ready; installer was skipped.
)

echo.
echo ============================================================
echo  BUILD SUCCESS
echo  EXE: %CD%\publish\PdfTemplateManager.exe
echo  Models: %CD%\publish\Models
echo  Installer: %CD%\installer\Output\PdfTemplateManager-Setup-x64.exe
echo ============================================================
echo.
pause
exit /b 0

:fail
echo.
echo [FAILED] Build stopped because of an error.
pause
exit /b 1
