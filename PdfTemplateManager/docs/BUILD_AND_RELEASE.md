# PDF Template Manager v0.4.3 · Build & Release

## 1. 开发机要求

- Windows 10 / 11 x64
- .NET 10 SDK
- Inno Setup 6（仅制作安装程序需要）

第一次缺少 Inno Setup 时可双击：

```text
setup-build-tools.bat
```

## 2. 模型目录

源码不再绑定任何绝对路径。推荐把两个软件和一份共享 PP-OCRv6 Det + Rec 模型放在同一项目总目录下：

```text
化妆品外包装印刷质量检测软件系统/
├─ 模型/
│  ├─ det-medium/
│  └─ rec-medium/
├─ PDF印刷模板管理软件/PdfTemplateManager-v0.4.3/
└─ 实时印刷质量检测软件/PackagingPrintInspector-v0.4.3/
```

`build-release.bat` 会按模型结构自动发现共享模型，不依赖“模型”这个中文名称。

如果自动发现失败：

```text
build-release.bat -ModelRoot "D:\OCRModels"
```

也可以设置环境变量 `COSMETICS_OCR_MODELS`。

## 3. 一键发布

双击：

```text
build-release.bat
```

内部会完成：

1. 验证 .NET 10 SDK；
2. 自动解析共享 Det + Rec 模型；
3. Restore / Release Build；
4. self-contained `win-x64` Publish；
5. 验证 `publish\Models` 已带完整模型；
6. 生成便携 ZIP；
7. 尝试准备 Microsoft Visual C++ x64 运行库；
8. 使用 Inno Setup 生成 Windows 安装程序。

## 4. 发布产物

```text
publish/
  PdfTemplateManager.exe
  *.dll
  Models/

release/
├─ portable/
│  └─ PdfTemplateManager-v0.4.3-win-x64-portable.zip
└─ installer/
   └─ PdfTemplateManager-Setup-v0.4.3-x64.exe
```

`publish` 是完整运行目录，不能只取其中一个 EXE 发给别人。

推荐给普通用户发送 `release\installer` 中的 Setup；安装包包含程序依赖、self-contained .NET 运行时和 OCR 模型。目标电脑不需要另外配置模型或 .NET Runtime。

## 5. 运行时模型选择

程序按以下优先级解析模型：

1. 用户手工选择并保存的模型根目录；
2. 程序自身 `Models`（发布版 / 安装版）；
3. 开发工作区附近自动发现的共享模型目录。

手工模型目录保存在：

```text
%LOCALAPPDATA%\PdfTemplateManager\preferences.json
```

## 6. 验证清单

- [ ] `publish\PdfTemplateManager.exe` 能启动；
- [ ] `publish\Models` 中有 Det + Rec ONNX；
- [ ] OCR 可识别中文 / 英文 / 数字；
- [ ] 关闭重开后仍记住手工模型目录；
- [ ] portable ZIP 在另一台 x64 Windows 解压后可运行；
- [ ] Setup 可安装、启动和卸载；
- [ ] 安装后的程序无需开发机源代码目录即可 OCR。
