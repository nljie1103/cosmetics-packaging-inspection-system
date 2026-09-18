# v0.4.3 build launcher fix

- Rewrote both `.bat` launchers as BOM-free ASCII/CRLF files for reliable `cmd.exe` parsing.
- Added launcher diagnostics and explicit checks for PowerShell and `scripts\build-release.ps1`.
- Kept the PowerShell build pipeline and model discovery logic from v0.4.2.
