@echo off
setlocal
cd /d "%~dp0"
echo ============================================================
echo  Download official PP-OCRv6 medium ONNX models
echo ============================================================
echo.
echo This downloads the official public Det and Rec ONNX models
echo into the local Models folder. Existing files are preserved.
echo.
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "scripts\prepare-models.ps1" -DownloadOfficial
if errorlevel 1 (
  echo.
  echo [FAILED] Model download/preparation failed.
  pause
  exit /b 1
)
echo.
echo [OK] Models are ready.
pause
