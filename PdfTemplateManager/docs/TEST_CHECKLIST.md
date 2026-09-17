# TEST CHECKLIST

本清单用于 Windows 10/11 x64 上的最终验收。建议使用老师提供的真实 PDF 与 PP-OCRv6 ONNX 模型。

## A. 环境

- [ ] `dotnet --list-sdks` 中存在 10.x SDK。
- [ ] `Models` 下存在 Det + Rec 两个 ONNX 模型。
- [ ] Rec 模型目录存在 `inference.yml` / `inference.json` 内嵌字典，或配套字符字典 txt。
- [ ] `powershell -ExecutionPolicy Bypass -File .\scripts\verify-environment.ps1 -StrictModels` 通过。

## B. PDF 基础功能

- [ ] 能打开 `samples` 中的测试 PDF。
- [ ] 页码、总页数、完整路径显示正确。
- [ ] 多页 PDF 可上一页/下一页。
- [ ] 鼠标滚轮缩放正常。
- [ ] 工具栏缩小 / 100% / 放大 / 适应窗口正常。
- [ ] 空格+左键、中键可拖动画面。
- [ ] 鼠标进入页面后水平+垂直大十字线跟随。

## C. ROI 与坐标

- [ ] 左键拖动能产生 ROI。
- [ ] ROI 最小尺寸过滤正常。
- [ ] ROI 信息显示 PDF point 坐标。
- [ ] 缩放后 ROI 对应原 PDF 的位置不变化。
- [ ] 平移后 ROI 对应原 PDF 的位置不变化。
- [ ] 切页后上一页 ROI / OCR 结果不会串到新页面。
- [ ] 清除选区后导出/OCR/保存状态正确禁用。

## D. 高清导出

- [ ] DPI 默认 600。
- [ ] DPI 72~1200 合法，非法输入会提示。
- [ ] 600 DPI 导出来自原 PDF 的重新渲染，而不是屏幕截图放大。
- [ ] 导出 PNG 像素尺寸与 ROI PDF point 尺寸、DPI 基本符合 `px = point / 72 * DPI`。
- [ ] 大 ROI 不会长期缓存多个 600 DPI 页面。

## E. OCR

- [ ] 启动时能自动发现本地 PP-OCRv6 medium Det/Rec。
- [ ] 模型缺失时不会自动改用在线 OCR/Tesseract。
- [ ] Det/Rec ONNX Session 只初始化一次并复用。
- [ ] 日志记录 Det/Rec input/output metadata。
- [ ] 中文、英文、数字可识别。
- [ ] 检测框经过 DB threshold / box score / unclip。
- [ ] 旋转文字框使用透视裁剪后送 Rec。
- [ ] OCR 结果按从上到下、同一行从左到右排序。
- [ ] 每行显示文字、置信度和缩略图。
- [ ] 点击 OCR 结果会在 PDF 上高亮对应区域。

## F. 保存模板

- [ ] `roi.png` 保存成功。
- [ ] `result.json` 保存成功，中文可直接阅读。
- [ ] `lines/line_001.png ...` 全部生成。
- [ ] JSON 保存源 PDF、页码、DPI、PDF point ROI、normalized ROI。
- [ ] 每行 JSON 保存文字、置信度、ROI 像素 polygon、页面 normalized polygon、截图路径。

## G. 发布

- [ ] `dotnet restore` 成功。
- [ ] `dotnet build -c Release` 0 errors。
- [ ] `build-release.bat` 成功。
- [ ] `publish\PdfTemplateManager.exe` 存在。
- [ ] `publish\Models` 中包含 Det + Rec 模型与配套配置/字典。
- [ ] 在未安装开发工具的 Windows 机器上，双击 EXE 可以启动。
- [ ] Inno Setup 可生成 `installer\Output\PdfTemplateManager-Setup-x64.exe`。
- [ ] 安装后从开始菜单/桌面快捷方式可运行，卸载正常。
