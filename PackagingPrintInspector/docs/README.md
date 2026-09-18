# Packaging Print Inspector v0.4.1

包装印刷质量检测软件，与 PDF Template Manager 配套使用。

## 核心能力

- `result.json + roi.png` 模板包；
- JSON v2 多区域 / reference_text / logicalFields；
- BMP / PNG / JPG / TIFF 实拍图；
- 多文件检测标签页与拖拽；
- 亮区轮廓 + ORB/RANSAC Homography 自动定位；
- 透视校正；
- PP-OCRv6 medium Det + Rec ONNX 本地推理；
- 固定文字、逻辑字段、参考值比对；
- OK / NG 判定与异常红框；
- 历史记录和 PDF 检测报告；
- .NET 10 WPF / win-x64 self-contained；
- portable ZIP + Inno Setup 安装程序。

## v0.4.1 路径与模型系统

代码不再包含开发者电脑的绝对模型路径。两个软件开发阶段只需共享一套 Det + Rec 模型。

运行时优先级：

1. 用户在“模型目录”中手工选择并记忆的目录；
2. 安装/发布目录内置 `Models`；
3. 开发工作区附近自动发现的共享模型。

“模型目录”现在使用真正的文件夹选择器，设置保存到：

```text
%LOCALAPPDATA%\PackagingPrintInspector\preferences.json
```

## 一键发布

双击：

```text
build-release.bat
```

输出：

```text
publish\PackagingPrintInspector.exe
release\portable\PackagingPrintInspector-v0.4.1-win-x64-portable.zip
release\installer\PackagingPrintInspector-Setup-v0.4.1-x64.exe
```

目标电脑使用安装版时无需安装 .NET Runtime，也无需单独准备 OCR 模型。

若开发机没有 Inno Setup 6，先运行：

```text
setup-build-tools.bat
```

## 数据目录

开发源码运行时继续使用项目内 `history / reports / logs`（可写时）。安装版使用用户可写目录：

- 日志：`%LOCALAPPDATA%\PackagingPrintInspector\logs`
- 历史：`%USERPROFILE%\Documents\PackagingPrintInspector\history`
- 报告：`%USERPROFILE%\Documents\PackagingPrintInspector\reports`

这样安装到 Program Files 后不会尝试把用户数据写入程序目录。
