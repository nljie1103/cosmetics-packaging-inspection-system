# STATIC VALIDATION

本文件记录当前会话中对源码完成的静态检查。它不是 Windows WPF 的运行时验收报告。

## 已完成检查

- 所有 `.xaml`、`.csproj` 均通过 XML 解析。
- `MainWindow.xaml` 中 17 个事件处理器引用均能在 code-behind 中找到。
- `PdfViewerControl.xaml` 中 9 个鼠标/捕获事件处理器引用均能在 code-behind 中找到。
- XAML 中 30 个 `StaticResource` / `DynamicResource` 引用均可在项目资源字典中解析到对应 key。
- 所有 C# 文件完成括号/引号/注释状态扫描，没有发现未闭合结构。
- 全项目没有 `TODO`、`NotImplementedException`、假 OCR 或 mock OCR 占位实现。
- `PdfRenderService` 的高清 ROI 路径使用 PDF bounds + 目标 DPI 从原 PDF 渲染，而不是预览图 resize。
- `PP-OCRv6` 路径包含 Det、DB 后处理、polygon unclip、透视裁剪、Rec、CTC decode、逐行排序。
- DB unclip 使用 Clipper2 的 round polygon offset，距离按 minimum-area box 的 `area * unclip_ratio / perimeter` 计算。
- Recognition padding 按 PaddleOCR 的零值 uint8 画布归一化后值 `-1` 处理。
- JSON 使用 UTF-8、camelCase、中文不强制 `\uXXXX` 转义。

## 当前环境限制

本开发容器没有安装 `dotnet` SDK，也不是 Windows WPF 运行环境；老师的 PP-OCRv6 大模型文件也没有上传到本会话。

因此当前不能诚实宣称：

- `dotnet restore` 已在这里执行成功；
- `dotnet build -c Release` 已在这里达到 0 errors；
- WPF 窗口已在 Windows 上实际点击验证；
- 老师本地 ONNX 已完成真实推理验证；
- 当前 ZIP 内已经包含编译好的 EXE。

Windows 机器上的最终验证入口是：

```text
scripts\verify-environment.ps1 -StrictModels
build-release.bat
```

`build-release.bat` 会优先从老师的：

```text
C:\Users\jack\Desktop\jiqixuexi\pdf
```

复制 Det + Rec 模型到项目 `Models`，随后 restore、Release build、self-contained publish，并在安装了 Inno Setup 6 时制作安装包。
