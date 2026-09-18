# PDF Template Manager v0.4.2 · Test Checklist

## 构建与发布

- [ ] 双击 `build-release.bat` 可自动找到共享 Det + Rec 模型。
- [ ] `publish\PdfTemplateManager.exe` 存在。
- [ ] `publish\Models` 至少包含 Det + Rec ONNX 与识别配置/字典信息。
- [ ] `release\portable\PdfTemplateManager-v0.4.2-win-x64-portable.zip` 生成。
- [ ] 安装 Inno Setup 后生成 `release\installer\PdfTemplateManager-Setup-v0.4.2-x64.exe`。
- [ ] 安装包可安装、启动、卸载。
- [ ] 安装后不依赖源码目录或开发机模型路径。

## 模型目录

- [ ] 自动使用 `publish/安装目录\Models`。
- [ ] “模型目录”可选择共享模型根目录。
- [ ] 关闭软件再打开后仍使用上次手工选择的模型目录。
- [ ] 手工目录被删除后可回退到程序内置模型。

## PDF / ROI / OCR

- [ ] 多 PDF 标签页正常。
- [ ] 长文件名悬停显示完整文件名。
- [ ] 缩放、拖动、适应窗口正常。
- [ ] Ctrl 可追加多 ROI。
- [ ] 区域 1 为视觉定位模板，区域 2+ 为参考文字。
- [ ] 默认 600 DPI 高清重渲染正确。
- [ ] PP-OCRv6 Det + Rec OCR 正常。
- [ ] 逐行截图和 result.json 正常。
- [ ] logicalFields 合并字段正常。
