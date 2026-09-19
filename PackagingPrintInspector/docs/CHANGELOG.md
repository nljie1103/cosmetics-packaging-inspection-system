## v0.5.0
- 修复 v0.4.9 模板引导 OCR 总是覆盖自由 OCR、导致表格场景批量假 NG 的回归。
- 改为自由 Det+Rec 主判定，模板引导 OCR 仅在缺失、低质量或明显裁字时保守兜底。
- 保留后台检测队列和标签页可切换能力。

## v0.4.9
- Inspection runs as a per-tab background task; users can switch to another task tab while detection continues.
- Multiple requested detections are queued through one inspection gate, avoiding concurrent full-resolution OpenCV/ONNX memory spikes while keeping the UI productive.
- Busy tabs show a processing badge and cannot be closed or have their template/image changed mid-run.
- Completed background tabs update their OK/NG badge even when they are not the active tab.

## v0.4.9

- Alignment release; retains v0.4.6 inspection behavior and safety fixes.

## v0.4.9

- 左侧“检测任务”工作流区域改为独立纵向滚动，小屏幕和缩小窗口时不再裁掉下方按钮。
- 检测时新增“模板坐标引导 OCR”：定位校正后，按模板已知文字坐标再次裁图识别，降低自由检测框裁切造成的假 NG。
- 模板文字比较优先读取 v2.1 `standardText`，旧模板无该字段时继续使用原始 `text`。
- OCR 裁剪增加安全边距，同时保留整图 OCR 作为参考值与意外文字检测的后备通道。

## v0.4.4

- 修复共享模型目录识别过宽的问题，只接受真实的 Det/Rec 模型目录。
- 发布时仅复制 Det + Rec 两个模型目录，避免误把历史源码树打入 publish。
- 清理旧 bin/obj 后再构建，降低生成文件污染风险。

﻿## v0.4.4

- Removed all fixed developer-machine model paths.
- The “模型目录” action now selects a real folder and remembers it across restarts.
- Added structural discovery of the shared PP-OCRv6 Det + Rec model folder in the clean project workspace.
- Added self-contained publish, portable ZIP, and Inno Setup installer outputs.
- Installer/portable releases include OCR models, so target PCs need no separate model directory or .NET runtime.
- Standardized writable history/report/log settings for installed builds.

## v0.3.0

- Added independent multi-inspection tabs for working with multiple source images in one application window.
- Each tab keeps its own template, source image, localization, OCR comparison result, history record, and report state.
- Image picker now supports multi-select; each source image opens as an independent inspection task.
- Reworked Windows Explorer drag/drop using PreviewDrop and a drop-enabled root surface; supports multiple images, template packages, and image folders.
- Dragging a template plus multiple images applies that template to the new independent inspection tabs.
- Long tab names keep ellipsis visually and show the complete file name on hover.

## v0.2.1

- Fixed intermittent first-render/small-text blur by enabling PerMonitorV2 DPI awareness, layout rounding, device-pixel snapping, Display text formatting, ClearType rendering, and fixed text hinting.
- Standardized UI font to Microsoft YaHei UI for deterministic Chinese glyph rendering.
- Replaced the inspection-view toolbar DockPanel with a two-column Grid and fixed the Fit button width to avoid fractional/overlapping layout.

# Packaging Print Inspector Changelog

## v0.2.0
- Added PDF Template Manager JSON v2.0 multi-region compatibility.
- `visual_template` remains the localization template; `reference_text` key/value lines are converted to expected values.
- Added logical-field comparison support for manually merged multi-line fields.
- Treats trailing decorative separators as OCR-equivalent for fixed labels (e.g. `箱数` vs `箱数/`).
- Generates annotated source/aligned history images with blue localization boundaries and red NG boxes.
- PDF reports now embed annotated localization/NG views instead of raw `aligned.png`.
- Report statistics now count all required fixed/logical/reference items consistently.

## v0.1.5

- Fixed C# compile failure caused by an accidentally multi-line interpolated string in the inspection failure dialog.
- Preserved v0.1.4 independent remembered directories for template JSON and source images.

# Changelog

## v0.1.4

- Independent persistent last-used folders for template JSON and source image pickers.
