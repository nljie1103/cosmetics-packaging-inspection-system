# Changelog

## 0.1.1

- Fixed `prepare-models.ps1` parsing failure on Windows PowerShell 5.1 caused by UTF-8-without-BOM Chinese text being decoded with the legacy ANSI code page.
- Rewrote build/model-preparation scripts as ASCII-only for compatibility with common Chinese Windows installations.
- Added automatic resource-root discovery for `%USERPROFILE%\Desktop\jiqixuexi\pdf` and a sibling `jiqixuexi\pdf` folder.
- Improved model validation so a Det + Rec pair is required rather than merely counting two arbitrary ONNX files.
- Prefer copying an existing teacher `paddle-models-onnx` bundle when available.
- Added `download-official-models.bat` as an optional fallback for the official public PP-OCRv6 medium ONNX models.
- Official-download fallback now obtains `inference.onnx`, `inference.yml`, and `inference.json` for both Det and Rec.
- Bumped application version to 0.1.1.
