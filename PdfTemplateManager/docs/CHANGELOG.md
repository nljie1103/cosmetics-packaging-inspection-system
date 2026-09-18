# v0.1.6

- Added a per-line copy button to every OCR result card.
- Added “复制全部” to copy all OCR text in current reading order.
- Renamed “打开输出目录” to “打开模板目录” and clarified that it opens the fixed template-package output folder.
- High-resolution ROI export now clearly states it only saves a PNG and offers “打开文件位置” after export.
- Template save confirmation now explicitly shows the template directory and explains `roi.png`, `result.json`, and `lines/`.
- Made Export / OCR / Save actions visually self-explanatory with secondary labels: PNG only, PP-OCRv6, JSON + line screenshots.
- Fixed DPI textbox clipping by widening the field and changing the custom textbox content-host padding/alignment.
- Bumped application / installer / build script version to 0.1.6.

# v0.1.5

- Fixed invisible text on primary/custom WPF buttons by propagating Button.Foreground through the custom ContentPresenter template.
- Improved disabled button colors so labels remain readable.
- Fixed stale status text that remained at “正在打开 PDF…” after a successful open/page render.
- Added clear post-open guidance: drag on the PDF to select an ROI; Export/OCR then become enabled.
- Added tooltips for disabled Export/OCR/Save buttons explaining the prerequisite state.
- Added a proper application icon (ICO + PNG) and embedded it into the EXE/window.
- Added simple vector toolbar icons for Open, Model Folder, Fit, Clear, Export, OCR, Save, and Output Folder.
- Updated installer metadata/icon and version to 0.1.5.

# v0.1.4

- Fixed self-contained publish failure `NETSDK1112`.
- Restore now explicitly targets `win-x64` and `SelfContained=true` before Release build/publish.
- Build script remains ASCII-only for Windows PowerShell/cmd compatibility.

# Changelog

## v0.1.2

- Fixed WPF XAML build error `MC3072`: `MouseMiddleButtonDown` / `MouseMiddleButtonUp` are not valid WPF XAML events.
- Middle-button panning now uses the supported `MouseDown` / `MouseUp` routed events and filters `MouseButton.Middle` in code-behind.
- Left-button ROI selection and Space+left-button panning behavior are unchanged.
- Updated assembly/package version and release-builder banner to 0.1.2.

## 0.1.1

- Fixed `prepare-models.ps1` parsing failure on Windows PowerShell 5.1 caused by UTF-8-without-BOM Chinese text being decoded with the legacy ANSI code page.
- Rewrote build/model-preparation scripts as ASCII-only for compatibility with common Chinese Windows installations.
- Added automatic resource-root discovery for `%USERPROFILE%\Desktop\jiqixuexi\pdf` and a sibling `jiqixuexi\pdf` folder.
- Improved model validation so a Det + Rec pair is required rather than merely counting two arbitrary ONNX files.
- Prefer copying an existing teacher `paddle-models-onnx` bundle when available.
- Added `download-official-models.bat` as an optional fallback for the official public PP-OCRv6 medium ONNX models.
- Official-download fallback now obtains `inference.onnx`, `inference.yml`, and `inference.json` for both Det and Rec.
- Bumped application version to 0.1.1.
