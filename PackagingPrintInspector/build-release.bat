@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

set "PROJECT=src\PackagingPrintInspector\PackagingPrintInspector.csproj"
set "MODEL_DST=%CD%\Models"
set "RESOURCE_MODELS=C:\Users\jack\Desktop\jiqixuexi\pdf\paddle-models-onnx"
set "PUBLISH_DIR=%CD%\publish"

cls
echo ============================================================
echo  PackagingPrintInspector - .NET 10 Release Builder v0.3.0
echo ============================================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
  echo [ERROR] dotnet SDK was not found in PATH.
  pause
  exit /b 1
)

echo [0/6] Preparing local PP-OCRv6 models...
if not exist "%MODEL_DST%" mkdir "%MODEL_DST%"
set /a MODEL_COUNT=0
for /r "%MODEL_DST%" %%F in (*.onnx) do set /a MODEL_COUNT+=1
if !MODEL_COUNT! LSS 2 (
  if exist "%RESOURCE_MODELS%" (
    echo       Copying teacher models from:
    echo       %RESOURCE_MODELS%
    robocopy "%RESOURCE_MODELS%" "%MODEL_DST%\paddle-models-onnx" /E /NFL /NDL /NJH /NJS /NC /NS >nul
  ) else (
    echo [WARN] Teacher model directory was not found:
    echo        %RESOURCE_MODELS%
    echo        You can still build, but OCR will require selecting a model directory at runtime.
  )
)
set /a MODEL_COUNT=0
for /r "%MODEL_DST%" %%F in (*.onnx) do set /a MODEL_COUNT+=1
echo       Found !MODEL_COUNT! ONNX model file(s).

echo [1/6] Restore for win-x64 self-contained publish...
dotnet restore "%PROJECT%" -r win-x64 /p:SelfContained=true
if errorlevel 1 goto :failed

echo [2/6] Release build...
dotnet build "%PROJECT%" -c Release -r win-x64 --self-contained true --no-restore
if errorlevel 1 goto :failed

echo [3/6] Self-contained win-x64 publish...
if exist "%PUBLISH_DIR%" rmdir /s /q "%PUBLISH_DIR%"
dotnet publish "%PROJECT%" -c Release -r win-x64 --self-contained true --no-restore -o "%PUBLISH_DIR%"
if errorlevel 1 goto :failed

echo [4/6] Verify publish payload...
if not exist "%PUBLISH_DIR%\PackagingPrintInspector.exe" (
  echo [ERROR] Published EXE was not found.
  goto :failed
)
set /a PUBLISHED_MODELS=0
for /r "%PUBLISH_DIR%\Models" %%F in (*.onnx) do set /a PUBLISHED_MODELS+=1
if !PUBLISHED_MODELS! LSS 2 (
  echo [WARN] Published build contains fewer than 2 ONNX files.
  echo        Runtime model auto-discovery can still use the classroom model directory.
) else (
  echo       Published models: !PUBLISHED_MODELS!
)

echo [5/6] Inno Setup installer...
set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if defined ISCC (
  "%ISCC%" "%CD%\installer\PackagingPrintInspector.iss"
  if errorlevel 1 goto :failed
) else (
  echo [WARN] Inno Setup compiler not found. Publish EXE is ready; installer was skipped.
)

echo [6/6] Done.
echo.
echo ============================================================
echo  BUILD SUCCESS
echo  EXE: %PUBLISH_DIR%\PackagingPrintInspector.exe
echo  Models: %PUBLISH_DIR%\Models
echo  Installer: %CD%\installer\Output\PackagingPrintInspector-Setup-x64.exe
echo ============================================================
echo.
pause
exit /b 0

:failed
echo.
echo [FAILED] Build stopped because of an error.
pause
exit /b 1
