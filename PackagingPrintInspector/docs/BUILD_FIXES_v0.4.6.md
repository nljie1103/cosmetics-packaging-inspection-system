# Build fixes v0.4.8

- Fixes Windows PowerShell 5.1 model-path discovery when the shared workspace model folder has a localized/non-ASCII name.
- The release PowerShell script no longer contains or depends on localized folder-name literals. It discovers a valid immediate Det + Rec bundle structurally.
- `build-release.bat` and `setup-build-tools.bat` remain ASCII/CRLF without BOM for `cmd.exe` compatibility.
- Release version updated to 0.4.8.
