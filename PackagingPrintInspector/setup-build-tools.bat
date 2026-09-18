@echo off
setlocal
where winget >nul 2>nul
if errorlevel 1 (
  echo [ERROR] winget was not found.
  echo Please install Inno Setup 6 manually, then run build-release.bat again.
  start "" "https://jrsoftware.org/isdl.php"
  pause
  exit /b 1
)
winget install --id JRSoftware.InnoSetup -e --accept-package-agreements --accept-source-agreements
pause
