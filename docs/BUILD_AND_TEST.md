# Windows 构建与功能验收

项目在历史早期包含两个分别编号的独立 WPF 工程，v0.4.0 起统一发行；两个程序仍然是独立的可执行工程。

## 开发环境

- Windows 10 / 11、.NET 10 SDK、x64；安装程序构建可选 Inno Setup。
- 用于 OCR 的 ONNX 模型位于仓库根目录 `模型/`，大文件使用 Git LFS；克隆后执行 `git lfs pull`。原资源 Release ZIP 仅作为备份。
- NuGet 依赖以检出版本中各自 `.csproj` 为准；旧版本不可直接套用最新版的构建条件。

## 构建最新版

```powershell
dotnet --info
dotnet restore .\PdfTemplateManager\PdfTemplateManager.sln
dotnet build .\PdfTemplateManager\PdfTemplateManager.sln -c Release
dotnet restore .\PackagingPrintInspector\PackagingPrintInspector.sln
dotnet build .\PackagingPrintInspector\PackagingPrintInspector.sln -c Release
```

对于历史独立版本，使用相应 `template-` 或 `inspector-` Tag 检出；不要将其与统一版 `v0.4.0` 及之后版本混用。

## 交付前验收

1. 检查两个 WPF 项目能够分别还原、编译和启动。
2. 在真实 Windows 中验证 PDF 模板加载、ROI 框选与 OCR 识别结果校对。
3. 测试检测器加载模板、图像定位、文字比对、标注、报告与历史记录。
4. 校验大图与中文路径、不同 DPI、多任务标签及后台队列。
5. 对两个模型 ZIP 及测试样本 ZIP 校验原件哈希；不声称离线 Git/ZIP 校验等同于运行或 OCR 准确度验收。
