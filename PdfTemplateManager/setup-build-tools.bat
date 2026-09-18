@echo off
setlocal EnableExtensions
cd /d "%~dp0"
echo [SETUP] Checking winget...
where winget >nul 2>&1
if errorlevel 1 (
  echo [ERROR] winget was not found.
  echo Please install Inno Setup 6 manually, then run build-release.bat again.
  start "" "https://jrsoftware.org/isdl.php"
  pause
  exit /b 1
)
echo [SETUP] Installing Inno Setup 6...
winget install --id JRSoftware.InnoSetup -e --accept-package-agreements --accept-source-agreements
set "EXIT_CODE=%ERRORLEVEL%"
echo.
if not "%EXIT_CODE%"=="0" echo [FAILED] Inno Setup installation returned exit code %EXIT_CODE%.
if "%EXIT_CODE%"=="0" echo [SETUP] Inno Setup installation finished.
pause
exit /b %EXIT_CODE%
