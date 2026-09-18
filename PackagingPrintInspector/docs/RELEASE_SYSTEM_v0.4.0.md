# v0.4.2 发布系统

## 目标

源码不依赖开发者电脑的绝对路径；两个软件可共用工作区中的一份 PP-OCRv6 Det + Rec 模型，而发布产物各自携带完整模型和 .NET 运行时。

## 推荐工作区

```text
化妆品外包装印刷质量检测软件系统/
├─ 模型/
│  ├─ det-medium/
│  │  └─ inference.onnx
│  └─ rec-medium/
│     └─ inference.onnx
├─ PDF印刷模板管理软件/
│  └─ PdfTemplateManager-v0.4.2/
└─ 实时印刷质量检测软件/
   └─ PackagingPrintInspector-v0.4.2/
```

“模型”这个文件夹名称只是推荐名称。构建脚本按 Det + Rec 结构识别，不写死中文文件夹名。

## 构建

双击 `build-release.bat`。

产物：

- `publish/`：完整可运行目录，不可只单独复制 EXE。
- `release/portable/*.zip`：完整便携版，目标电脑解压即可运行。
- `release/installer/*Setup*.exe`：安装版，包含 .NET self-contained 运行时、程序依赖和 PP-OCRv6 模型。

若未安装 Inno Setup 6，先运行 `setup-build-tools.bat`，再重新构建。

## 模型路径优先级

运行时按以下顺序查找：

1. 用户在“模型目录”中手工选择并记忆的目录；
2. 程序安装/发布目录下的 `Models`；
3. 开发源码目录附近可识别的共享模型目录。

因此安装给其他电脑后不依赖开发机目录。
