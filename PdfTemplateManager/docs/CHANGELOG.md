## v0.5.0
- 修复“保存校对”主按钮文字与背景对比度不足，按钮文字固定为白色。
- 保留 v0.4.9 后台 OCR / 标签页可切换能力。

## v0.4.9
- OCR is now a per-tab background task: the running PDF tab is locked, but the top tab strip stays usable.
- Other PDF tabs remain interactive while OCR is running; additional OCR jobs can be queued safely.
- Tab headers show processing/error badges, and busy tabs cannot be closed accidentally.
- Shared ONNX inference is serialized with an OCR gate to avoid excessive memory use and session replacement races.

## v0.4.9

- Fixed the standard-text correction dialog being clipped at the bottom on small windows/high DPI.
- Correction and logical-field dialogs are now resizable, scrollable, and keep action buttons visible.

## v0.4.9

- Fixed read-only EffectiveText WPF binding crash.
- Prevented recursive global error dialogs.

## v0.4.9

- 新增 OCR 标准文字校对：保留原始 OCR 文本，同时保存人工确认的 `standardText`，检测软件优先使用经校对标准。
- OCR 截图裁剪增加安全边距，降低字符边缘被截断导致的 `兔/免`、`0/O`、漏首字等不稳定识别。
- 模板 JSON schema 更新为 2.1；旧 v2.0 模板仍兼容，未提供 `standardText` 时自动回退到原 OCR 文本。

## v0.4.4

- 修复共享模型目录识别过宽的问题，只接受真实的 Det/Rec 模型目录。
- 发布时仅复制 Det + Rec 两个模型目录，避免误把历史源码树打入 publish。
- 清理旧 bin/obj 后再构建，降低生成文件污染风险。

﻿## v0.4.4

- Removed all developer-machine absolute-path dependencies from runtime and release code.
- Added remembered custom PP-OCRv6 model folder under LocalAppData preferences.
- Added structural discovery of the clean shared Det + Rec model folder.
- Reworked release packaging: self-contained publish folder, portable ZIP, and Inno Setup installer.
- Published/installed builds now carry their own model payload and do not depend on the source workspace.
- Standardized user-writable logs/output paths for installed builds.

## v0.3.2

- Long PDF tab names continue to use ellipsis, but hovering the tab now shows the complete PDF file name for 30 seconds.
- Tooltip is attached to both the tab container and file-name text for reliable discovery.

## v0.3.1

- Fixed intermittent first-render/small-text blur by enabling PerMonitorV2 DPI awareness, layout rounding, device-pixel snapping, Display text formatting, ClearType rendering, and fixed text hinting.
- Standardized UI font to Microsoft YaHei UI for deterministic Chinese glyph rendering.

## v0.3.0

- Added multi-ROI template authoring: normal drag creates Region 1 (visual template), Ctrl+drag appends reference-text regions.
- Added OCR over all selected regions and structured JSON v2.0 (`regions`, `allLines`, `logicalFields`) while keeping legacy `region`, `image`, `lines`.
- Added logical-field merge workflow for wrapped labels such as `箱数/` + `重量` → `箱数/重量`, with editable corrected field text.
- Added multi-region PNG export and per-region screenshots in saved template packages.
- Region 1 remains `roi.png` for downstream visual localization; additional regions are stored under `regions/`.
- Rebuilt the application PNG/ICO with transparent outer canvas to remove the large white border around the icon.

## v0.2.1

- Replaced all application icon assets with the user-selected PDF OCR icon (`Assets/AppIcon.png` and `Assets/AppIcon.ico`).
- Updated EXE/window/installer icon usage to point to the refreshed icon asset.

# v0.2.0

- Added Chrome-style multi-PDF workspace tabs. Each PDF keeps its own page, ROI, DPI, zoom, OCR result, cache, and template-save state while switching tabs.
- Open dialog now supports selecting multiple PDFs at once. Duplicate paths switch to the existing tab instead of opening a second copy.
- Added drag-and-drop for one or many PDF files anywhere in the application window, with a drop overlay.
- Added per-tab close buttons and warning when closing a tab that has OCR results not yet saved as a template.
- Added unsaved-result warning when exiting the application.
- Added explanatory tooltip for the page counter / previous / next controls.
- Fixed the empty-state primary button text contrast and updated it to “选择一个或多个 PDF”.
- Replaced the application icon with the project-specific PDF + OCR/template icon.
- Multi-document state restoration now restores each tab's ROI, OCR list, DPI and zoom when switching back.

# v0.1.7

- Saved OCR line screenshots now use the actual recognized text as the PNG filename instead of `line_001.png`, `line_002.png`, etc.
- Example: `生产批号.png`, `限用日期.png`, `箱数／.png`, `重量.png`.
- Windows-invalid filename characters are converted to visually equivalent full-width characters, so `箱数/` becomes `箱数／.png` instead of losing the slash.
- Duplicate OCR texts are preserved safely as `供应商.png`, `供应商 (2).png`, etc.
- Reserved Windows device names and excessively long OCR text are handled safely.
- `result.json` now records the new readable `lines/<识别文字>.png` relative paths.
- Application / installer / release-builder version bumped to 0.1.7.

# v0.1.6

- Added per-line OCR copy action and `复制全部`.
- Renamed output-folder action to `打开模板目录`.
- Clarified `导出高清区域` vs `保存模板` workflows.
- Added post-export file-location action and post-save template-folder action.
- Improved DPI textbox layout and visibility.
