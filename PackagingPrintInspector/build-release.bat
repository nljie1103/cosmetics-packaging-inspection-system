@echo off
setlocal EnableExtensions
cd /d "%~dp0"
echo ============================================================
echo [LAUNCHER] Starting PackagingPrintInspector release build...
echo [LAUNCHER] Root: %CD%
echo ============================================================
if not exist "%~dp0scripts\build-release.ps1" (
  echo [ERROR] scripts\build-release.ps1 was not found.
  echo [ERROR] Please re-extract the complete source package.
  echo.
  pause
  exit /b 2
)
where powershell.exe >nul 2>&1
if errorlevel 1 (
  echo [ERROR] Windows PowerShell was not found.
  echo.
  pause
  exit /b 3
)
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build-release.ps1" %*
set "EXIT_CODE=%ERRORLEVEL%"
echo.
if not "%EXIT_CODE%"=="0" echo [FAILED] Release build failed with exit code %EXIT_CODE%.
if "%EXIT_CODE%"=="0" echo [LAUNCHER] Release build finished successfully.
echo.
pause
exit /b %EXIT_CODE%
