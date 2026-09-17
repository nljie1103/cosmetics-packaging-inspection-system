# BUILD_AND_RELEASE

## 环境

- Windows 10 / Windows 11 x64
- .NET SDK 10.x（老师提供 10.0.401 可用）
- 可选：Inno Setup 6.7.3

确认：

```powershell
dotnet --info
dotnet --list-sdks
```

## 模型

优先运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1
```

若需要官方公开模型：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\prepare-models.ps1 -DownloadOfficial
```


## 构建前环境自检

建议先执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\verify-environment.ps1 -StrictModels
```

如果 `Models` 尚未准备好，先运行 `prepare-models.ps1`；`build-release.bat` 也会自动尝试从老师的资源目录复制。

## Restore

```powershell
dotnet restore .\src\PdfTemplateManager\PdfTemplateManager.csproj `
  -r win-x64 `
  /p:SelfContained=true
```

## Release Build

```powershell
dotnet build .\src\PdfTemplateManager\PdfTemplateManager.csproj -c Release
```

目标：0 errors。

## Self-contained Publish

```powershell
dotnet publish .\src\PdfTemplateManager\PdfTemplateManager.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o .\publish `
  /p:PublishSingleFile=false
```

本项目不强求真正物理单文件，因为 ONNX Runtime、OpenCvSharp、PDFium/SkiaSharp 都包含原生组件，而且 OCR 模型本身应作为外部资源保留。

最终入口：

```text
publish\PdfTemplateManager.exe
```

该 publish 目录整体复制到另一台 Windows x64 机器即可运行，不要求目标机另装 .NET Runtime。

## Inno Setup

如果 Inno Setup 6 已安装：

```text
installer\PdfTemplateManager.iss
```

用 ISCC 编译后输出：

```text
installer\Output\PdfTemplateManager-Setup-x64.exe
```

## 最简方式

直接双击项目根目录：

```text
build-release.bat
```

它会串行执行 restore、build、publish，并在找到 Inno Setup 时继续制作安装包。

## 真实 Windows 验证清单

- [ ] 打开课程测试 PDF
- [ ] 页面显示正常
- [ ] 上一页/下一页正常
- [ ] 滚轮缩放正常
- [ ] 100% / 适应窗口正常
- [ ] 空格+左键 / 中键拖动正常
- [ ] 大十字跟随鼠标
- [ ] ROI 拉框正常
- [ ] 缩放后 ROI 不漂移
- [ ] 默认 600 DPI
- [ ] 导出像素尺寸与 PDF point × DPI / 72 相符
- [ ] Det 模型加载
- [ ] Rec 模型加载
- [ ] 字典匹配输出类别数
- [ ] 中文/英文/数字 OCR
- [ ] 逐行结果顺序合理
- [ ] 每行截图生成
- [ ] result.json 中文可读
- [ ] 点击结果可高亮 PDF 对应区域
- [ ] publish 中的 EXE（不是 dotnet run）可直接启动
- [ ] 安装包安装/卸载正常


## v0.1.4: NETSDK1112 修复

Self-contained 发布需要在 NuGet restore 阶段就指定目标 RID，否则 SDK 可能不会把 `Microsoft.NETCore.App.Runtime.win-x64` 与 `Microsoft.WindowsDesktop.App.Runtime.win-x64` 运行时包写入 assets。

因此构建脚本现在先执行：

```powershell
dotnet restore .\src\PdfTemplateManager\PdfTemplateManager.csproj -r win-x64 /p:SelfContained=true
```

之后的 `dotnet publish ... --no-restore` 才能安全复用该 restore 结果。
