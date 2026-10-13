# 更新记录 / CHANGELOG

以下版本描述由同版源码、构建修复文档及相邻 Git 树差异交叉核验。历史提交是依据已保存原始开发包重建，不冒充原生 Git 日志。

## v0.5.0 · 2026-09-19

**修复模板引导 OCR 覆盖自由识别导致的假 NG**

- 自由 Det+Rec 重新成为主判定；模板引导 OCR 仅作为低质量/缺失文本兜底
- 保留多任务标签页和后台检测队列，避免表格场景批量假 NG

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.5.0.zip, PdfTemplateManager-Source-v0.5.0.zip, PackagingPrintInspector-Source-v0.5.0.zip。

## v0.4.9 · 2026-09-19

**检测与 OCR 改为独立标签页后台任务队列**

- 检测器将检查任务放入后台串行队列，避免并发全图推理挤占内存
- 模板管理器将 OCR 放入独立标签页后台队列，其他标签页可继续操作

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.9.zip, PdfTemplateManager-Source-v0.4.9.zip, PackagingPrintInspector-Source-v0.4.9.zip。

## v0.4.8 · 2026-09-19

**修复高 DPI 下文字校对窗口按钮被裁切**

- 文字校对、逻辑字段对话框适应高 DPI 和小窗口
- 对话框支持调整尺寸与滚动，底部保存/取消按钮保持可见

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.8.zip, PdfTemplateManager-Source-v0.4.8.zip, PackagingPrintInspector-Source-v0.4.8.zip。

## v0.4.7 · 2026-09-19

**修复 OCR 只读绑定异常与递归错误弹窗**

- 修复只读 EffectiveText 绑定模式引发的 WPF 错误
- 限制 Dispatcher 未处理异常导致的重复递归弹窗

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.7.zip, PdfTemplateManager-Source-v0.4.7.zip, PackagingPrintInspector-Source-v0.4.7.zip。

## v0.4.6 · 2026-09-19

**修复中文路径环境中的模型发现与发布**

- Windows PowerShell 5.1 下不再依赖中文模型路径字面量
- 改按模型目录结构查找 Det/Rec，继续使用 ASCII/CRLF 构建启动脚本

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.6.zip, PdfTemplateManager-Source-v0.4.6.zip, PackagingPrintInspector-Source-v0.4.6.zip。

## v0.4.5 · 2026-09-19

**加入 OCR 标准文本校对与模板坐标复核**

- 模板管理器新增 OCR 人工确认标准文本 standardText
- 检测器增加模板坐标引导 OCR 与裁剪安全边距

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.5.zip, PdfTemplateManager-Source-v0.4.5.zip, PackagingPrintInspector-Source-v0.4.5.zip。

## v0.4.4 · 2026-09-18

**修复 BAT 启动脚本编码与命令解释问题**

- 将两个 BAT 启动器统一改为无 BOM ASCII/CRLF
- 增加 PowerShell 和编译脚本存在性检查，降低 cmd.exe 解析失败风险

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.4.zip, PdfTemplateManager-Source-v0.4.4.zip, PackagingPrintInspector-Source-v0.4.4.zip。

## v0.4.3 · 2026-09-18

**修复 WPF XAML 生成与模型构建残留污染**

- 补全 WPF XAML 显式编译项，解决 InitializeComponent 与命名控件生成失败
- 构建前清理 bin/obj，并分别发布 Det/Rec 模型目录

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.3.zip, PdfTemplateManager-Source-v0.4.3.zip, PackagingPrintInspector-Source-v0.4.3.zip。

## v0.4.2 · 2026-09-18

**修复 Det/Rec 模型根目录识别与发布过滤**

- 收紧共享模型路径判定，仅接受直接包含 Det/Rec 的目录
- 避免把父级历史源码目录作为模型文件复制到发布目录

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.2.zip, PdfTemplateManager-Source-v0.4.2.zip, PackagingPrintInspector-Source-v0.4.2.zip。

## v0.4.1 · 2026-09-18

**调整首轮整包发布与双软件构建配置**

- 更新统一源码发布的构建/打包布局，附带两个独立工程交付 ZIP
- 以本版源码与上一版实际 Diff 为准，不推断未记录的功能修复

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.1.zip, PdfTemplateManager-Source-v0.4.1.zip, PackagingPrintInspector-Source-v0.4.1.zip。

## v0.4.0 · 2026-09-18

**移除开发机绝对路径并完善 OCR 模型部署**

- Removed all fixed developer-machine model paths.
- The “模型目录” action now selects a real folder and remembers it across restarts.
- Added structural discovery of the shared PP-OCRv6 Det + Rec model folder in the clean project workspace.
- Removed all developer-machine absolute-path dependencies from runtime and release code.
- Added remembered custom PP-OCRv6 model folder under LocalAppData preferences.

原始源码：CosmeticsPackagingInspectionSystem-Source-v0.4.0.zip, PdfTemplateManager-Source-v0.4.0.zip, PackagingPrintInspector-Source-v0.4.0.zip。

## template-v0.3.2 · 2026-09-18

**标签悬停展示完整 PDF 文件名**

- Long PDF tab names continue to use ellipsis, but hovering the tab now shows the complete PDF file name for 30 seconds.
- Tooltip is attached to both the tab container and file-name text for reliable discovery.

原始源码：PdfTemplateManager-Source-v0.3.2.zip。

## inspector-v0.3.0 · 2026-09-18

**新增多图检测标签页及拖放任务**

- Added independent multi-inspection tabs for working with multiple source images in one application window.
- Each tab keeps its own template, source image, localization, OCR comparison result, history record, and report state.
- Image picker now supports multi-select; each source image opens as an independent inspection task.

原始源码：PackagingPrintInspector-Source-v0.3.0.zip。

## inspector-v0.2.1 · 2026-09-18

**修复高 DPI 文字模糊及工具栏布局**

- Fixed intermittent first-render/small-text blur by enabling PerMonitorV2 DPI awareness, layout rounding, device-pixel snapping, Display text formatting, ClearType rendering, and fixed text hinting.
- Standardized UI font to Microsoft YaHei UI for deterministic Chinese glyph rendering.
- Replaced the inspection-view toolbar DockPanel with a two-column Grid and fixed the Fit button width to avoid fractional/overlapping layout.

原始源码：PackagingPrintInspector-Source-v0.2.1.zip。

## template-v0.3.1 · 2026-09-18

**修复高 DPI 下首次渲染与小字模糊**

- Fixed intermittent first-render/small-text blur by enabling PerMonitorV2 DPI awareness, layout rounding, device-pixel snapping, Display text formatting, ClearType rendering, and fixed text hinting.
- Standardized UI font to Microsoft YaHei UI for deterministic Chinese glyph rendering.

原始源码：PdfTemplateManager-Source-v0.3.1.zip。

## inspector-v0.2.0 · 2026-09-18

**支持多区域模板 JSON v2 与标注检测报告**

- Added PDF Template Manager JSON v2.0 multi-region compatibility.
- `visual_template` remains the localization template; `reference_text` key/value lines are converted to expected values.
- Added logical-field comparison support for manually merged multi-line fields.

原始源码：PackagingPrintInspector-Source-v0.2.0.zip。

## template-v0.3.0 · 2026-09-18

**新增多 ROI、参考文本区域及逻辑字段合并**

- Added multi-ROI template authoring: normal drag creates Region 1 (visual template), Ctrl+drag appends reference-text regions.
- Added OCR over all selected regions and structured JSON v2.0 (`regions`, `allLines`, `logicalFields`) while keeping legacy `region`, `image`, `lines`.
- Added logical-field merge workflow for wrapped labels such as `箱数/` + `重量` → `箱数/重量`, with editable corrected field text.

原始源码：PdfTemplateManager-Source-v0.3.0.zip。

## inspector-v0.1.6 · 2026-09-18

**修复历史窗口和应用启动相关问题**

- 更新应用启动与历史结果窗口源码及构建修复说明
- 保留此前独立记忆模板与图像目录功能

原始源码：PackagingPrintInspector-Source-v0.1.6.zip。

## inspector-v0.1.5 · 2026-09-18

**修复异常提示字符串引起的 C# 编译失败**

- Fixed C# compile failure caused by an accidentally multi-line interpolated string in the inspection failure dialog.
- Preserved v0.1.4 independent remembered directories for template JSON and source images.

原始源码：PackagingPrintInspector-Source-v0.1.5.zip。

## inspector-v0.1.4 · 2026-09-18

**分别保存模板与待检图像的最近目录**

- Independent persistent last-used folders for template JSON and source image pickers.

原始源码：PackagingPrintInspector-Source-v0.1.4.zip。

## inspector-v0.1.3 · 2026-09-18

**完善检测操作指引及编译回归检查**

- 新增构建问题说明和静态验收记录
- 完善中英文使用指南及应用入口

原始源码：PackagingPrintInspector-Source-v0.1.3.zip。

## inspector-v0.1.2 · 2026-09-18

**修复 PDF 报告和安装包生成问题**

- 更新 PDF 报告生成服务与 Windows 安装构建文件
- 实际修订细节以同版本 BUILD_FIXES 与源码 Diff 为准

原始源码：PackagingPrintInspector-Source-v0.1.2.zip。

## inspector-v0.1.1 · 2026-09-18

**修复发布工程与历史记录模块构建问题**

- 修订安装器和历史记录相关构建文件
- 实际修订细节以同版本 BUILD_FIXES 与源码 Diff 为准

原始源码：PackagingPrintInspector-Source-v0.1.1.zip。

## inspector-v0.1.0 · 2026-09-18

**建立印刷图像检测、模板定位及报告工程**

- 建立检测器 WPF 应用、历史记录、PDF 报告与印刷图像定位相关源码
- 保留独立于模板管理器的早期版本号和历史交付包

原始源码：PackagingPrintInspector-Source-v0.1.0.zip。

## template-v0.2.0 · 2026-09-18

**新增多 PDF 标签页与独立 OCR 工作区**

- Added Chrome-style multi-PDF workspace tabs. Each PDF keeps its own page, ROI, DPI, zoom, OCR result, cache, and template-save state while switching tabs.
- Open dialog now supports selecting multiple PDFs at once. Duplicate paths switch to the existing tab instead of opening a second copy.
- Added drag-and-drop for one or many PDF files anywhere in the application window, with a drop overlay.

原始源码：PdfTemplateManager-Source-v0.2.0.zip。

## template-v0.1.7 · 2026-09-18

**OCR 截图采用识别文本命名并完善模板保存**

- Saved OCR line screenshots now use the actual recognized text as the PNG filename instead of `line_001.png`, `line_002.png`, etc.
- Example: `生产批号.png`, `限用日期.png`, `箱数／.png`, `重量.png`.
- Windows-invalid filename characters are converted to visually equivalent full-width characters, so `箱数/` becomes `箱数／.png` instead of losing the slash.

原始源码：PdfTemplateManager-Source-v0.1.7.zip。

## template-v0.1.6 · 2026-09-18

**新增 OCR 逐行及批量复制操作**

- Added a per-line copy button to every OCR result card.
- Added “复制全部” to copy all OCR text in current reading order.
- Renamed “打开输出目录” to “打开模板目录” and clarified that it opens the fixed template-package output folder.

原始源码：PdfTemplateManager-Source-v0.1.6.zip。

## template-v0.1.5 · 2026-09-17

**修复按钮文字不可见并改善 PDF 选区交互**

- Fixed invisible text on primary/custom WPF buttons by propagating Button.Foreground through the custom ContentPresenter template.
- Improved disabled button colors so labels remain readable.
- Fixed stale status text that remained at “正在打开 PDF…” after a successful open/page render.

原始源码：PdfTemplateManager-Source-v0.1.5.zip。

## template-v0.1.4 · 2026-09-17

**修复 win-x64 自包含发布 NETSDK1112 错误**

- Fixed self-contained publish failure `NETSDK1112`.
- Restore now explicitly targets `win-x64` and `SelfContained=true` before Release build/publish.
- Build script remains ASCII-only for Windows PowerShell/cmd compatibility.

原始源码：PdfTemplateManager-Source-v0.1.4.zip。

## template-v0.1.3 · 2026-09-17

**修复 ONNX Runtime API 与 WPF 编译兼容问题**

- 补充 GlobalUsings，适配 WPF XAML 临时编译工程
- 修正 ONNX Runtime Dimensions 属性及 YAML 字符串解析兼容性

原始源码：PdfTemplateManager-Source-v0.1.3.zip。

## template-v0.1.2 · 2026-09-17

**修复 WPF 中键拖动画布的 XAML 编译错误**

- Fixed WPF XAML build error `MC3072`: `MouseMiddleButtonDown` / `MouseMiddleButtonUp` are not valid WPF XAML events.
- Middle-button panning now uses the supported `MouseDown` / `MouseUp` routed events and filters `MouseButton.Middle` in code-behind.
- Left-button ROI selection and Space+left-button panning behavior are unchanged.

原始源码：PdfTemplateManager-Source-v0.1.2.zip。

## template-v0.1.1 · 2026-09-17

**修复 PowerShell 模型准备脚本中文编码问题**

- 本版确有源文件变化；具体变更见对应发行源码及版本技术文档

原始源码：PdfTemplateManager-Source-v0.1.1.zip。

## template-v0.1.0 · 2026-09-17

**建立 PDF 预览、ROI 选区及 PaddleOCR 工程**

- 创建 PDF 渲染、ROI 选区、OCR 检测识别与模板保存的 WPF 工程
- 包括模型解析、OCR 行识别与 PDF 页面预览相关模块

原始源码：PdfTemplateManager-Source-v0.1.0.zip。

