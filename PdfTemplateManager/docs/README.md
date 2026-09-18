# PDF Template Manager

面向化妆品标签视觉质检项目的 **PDF 标准模板生成工具**。

本版本对应课程第一阶段需求：从标准 PDF 中人工框选标签区域，按目标 DPI 从原始 PDF 高清渲染，使用本地 PP-OCRv6 Det + Rec 模型逐行识别，并把 ROI、逐行截图和 JSON 标准数据保存下来。

## 功能

- 手动选择 PDF 文件；支持多页。
- PDF 预览、鼠标滚轮缩放、按钮缩放、100%、适应窗口。
- 空格+左键或中键拖动画面。
- 鼠标大十字辅助线。
- 左键自由拉框选择 ROI；内部保存归一化 PDF 页面坐标，缩放/平移不会改变 ROI 对原页面的位置。
- DPI 可调，默认 600，范围 72–1200。
- 高清导出不是截图放大：ROI 会映射回 PDF point 坐标，再由 PDFium 从原始 PDF 按目标 DPI 重新渲染。
- 本地 PP-OCRv6 ONNX：Detection → DB 后处理 → 四边形透视裁剪 → Recognition → CTC decode。
- 逐行 OCR、置信度、文字四边形、阅读顺序排序。
- 每行 OCR 保存独立 PNG，方便调试。
- JSON 使用 UTF-8，中文直接可读。
- 点击 OCR 结果可在 PDF 页面高亮对应文字区域。
- 明亮、现代、shadcn-inspired 的原生 WPF 工业 UI。
- 日志与常见异常处理。
- Self-contained win-x64 发布和 Inno Setup 安装脚本。

## 技术栈

- C# / .NET 10 / WPF
- PDFtoImage 5.4.0（PDFium + SkiaSharp）
- Microsoft.ML.OnnxRuntime 1.30.0
- OpenCvSharp4.Windows 4.13.0.20260627
- Clipper2 2.0.0（DB unclip 多边形偏移）
- PP-OCRv6 medium detection + recognition ONNX

## 项目结构

```text
PdfTemplateManager/
├─ PdfTemplateManager.sln
├─ src/PdfTemplateManager/
├─ Models/
├─ samples/
├─ scripts/build-release.ps1
├─ docs/
├─ output/
├─ logs/
├─ publish/
├─ installer/PdfTemplateManager.iss
└─ build-release.bat
```

## 模型与干净工作区

两个软件共用一套 **PP-OCRv6 Det + Rec ONNX**。v0.4.1 不再绑定任何固定盘符、Windows 用户名或旧课堂路径。

推荐工作区：

```text
化妆品外包装印刷质量检测软件系统/
├─ 模型/
│  ├─ det-medium/
│  └─ rec-medium/
├─ PDF印刷模板管理软件/PdfTemplateManager-v0.4.1/
└─ 实时印刷质量检测软件/PackagingPrintInspector-v0.4.1/
```

`模型` 只是推荐名称；构建脚本依据 Det + Rec 结构自动发现。也可通过 `-ModelRoot` 或环境变量 `COSMETICS_OCR_MODELS` 指定。

运行时优先使用用户记忆的模型目录，其次使用程序自身 `Models`，开发模式下再扫描源码工作区附近的共享模型目录。

发布时模型会复制进 `publish\Models`，因此便携版和安装版在其他电脑上不需要额外模型目录。

## 开发运行

安装 .NET 10 SDK 后：

```powershell
dotnet restore .\src\PdfTemplateManager\PdfTemplateManager.csproj
dotnet run --project .\src\PdfTemplateManager\PdfTemplateManager.csproj
```

## 软件操作

1. 点击 **打开 PDF**。
2. 鼠标滚轮缩放；空格+左键或中键拖动页面。
3. 移动鼠标可看到贯穿页面的大十字辅助线。
4. 左键拖出需要作为标准模板的矩形区域。
5. 设置 DPI；默认 600。
6. 点击 **导出高清区域（仅保存 PNG）**：手动选择保存位置，只导出当前 ROI 的高清 PNG，不生成模板 JSON。导出完成后可直接打开该文件所在位置。
7. 点击 **OCR 识别**，程序加载本地 PP-OCRv6 并逐行识别。
8. 右侧查看文字、置信度和文字截图；点击一行可高亮原 PDF 中的对应位置。每行右侧的复制按钮可复制单行文字，顶部 **复制全部** 可按阅读顺序复制全部 OCR 文本。
9. 点击 **保存模板（JSON + 逐行截图）**，在固定模板目录中生成 `roi.png`、`result.json` 和 `lines/`；保存后程序会显示具体模板目录并可直接打开。
10. 右下角 **打开模板目录** 只打开正式模板包的固定输出根目录，它与“导出高清区域”时手动选择的 PNG 保存位置不是同一个概念。

## 输出示例

```text
output/
└─ 某标签_p1_20260917_123456/
   ├─ roi.png
   ├─ result.json
   └─ lines/
      ├─ 供应商.png
      ├─ HYNTOOR黑兔.png
      └─ ...
```

`result.json` 中同时保存：

- 源 PDF 与页码
- DPI
- PDF 页面 point 尺寸（1 point = 1/72 inch）
- ROI 的 PDF point 坐标
- ROI 的页面归一化坐标
- 每行文字、置信度
- 每行四边形（ROI 像素坐标）
- 每行对应的页面归一化四边形
- 每行截图路径

## 600 DPI 的实现

本项目没有把屏幕预览截图放大。

实际链路是：

```text
WPF 预览上的 ROI
→ 页面归一化坐标
→ PDF page point 坐标
→ PDFium 以目标 DPI 重新渲染 Bounds
→ 高清 ROI PNG
```

这样缩小预览后框选，也不会损失原 PDF 的矢量细节。

## OCR 实现说明

当前 PP-OCRv6 pipeline：

```text
ROI
→ Det resize / Normalize / CHW
→ ONNX Det
→ DB threshold + box score + Clipper2 round polygon unclip
→ Text quadrilateral
→ Perspective crop
→ Rec resize / normalize / padding
→ ONNX Rec
→ CTC decode
→ Reading order sort
```

第一版只接 Det + Rec，暂不强行加入老师资源中的 UVDoc、PP-DocLayoutV3、doc orientation、textline orientation；它们可用于后续实物扫描图的展平、方向校正和版面处理。

## 一键构建发布

Windows 上双击：

```text
build-release.bat
```

脚本会：

1. 检查 .NET 10 SDK
2. 检查/复制老师本地 PP-OCRv6 Det + Rec 模型
3. restore
4. Release build
5. self-contained win-x64 publish，并校验 EXE 与发布模型
6. 如果检测到 Inno Setup 6，继续生成安装包

最终：

```text
publish\PdfTemplateManager.exe
release\installer\PdfTemplateManager-Setup-v0.4.1-x64.exe
```

详见 `BUILD_AND_RELEASE.md`。


## 最终验收

Windows 上编译后请按 `docs/TEST_CHECKLIST.md` 逐项验证 PDF、ROI、600 DPI、PP-OCRv6、JSON 与发布包。

本会话已经完成的静态检查和无法在 Linux 容器内完成的 Windows 验证边界，见 `docs/STATIC_VALIDATION.md`。

## v0.3.0 多区域模板与逻辑字段

同一个模板现在可以包含多个不连续的 PDF 区域：

- 普通左键拖框：创建/替换区域 1。区域 1 的角色固定为 `visual_template`，保存为根目录 `roi.png`，供后续印刷检测软件进行视觉定位。
- `Ctrl + 左键拖框`：追加区域 2、3……，角色为 `reference_text`，适合框选设计稿中单独放置的批次说明、生产日期、生产批号、限用日期等参考文字。
- `Delete`：删除最后一个区域。
- “清除全部选区”：清除所有区域。

OCR 会依次处理全部区域。保存后的 `result.json` 版本为 2.0，并新增：

- `regions`：每个 ROI 的角色、PDF 坐标、高清图和 OCR 行；
- `allLines`：所有区域的原始 OCR 行；
- `logicalFields`：人工建立的业务字段合并关系。

为兼容旧版检测软件，根级 `region`、`image`、`lines` 仍保留，并对应区域 1。

### 逻辑字段合并

窄表格中的一个业务字段可能被排版成多行，例如：

```text
箱数/
重量
```

它实际表示一个字段 `箱数/重量`。OCR 完成后，可在右侧列表按住 `Ctrl` 选择多行，点击“合并字段”，并在弹窗中确认或修正字段名称。原始 OCR 行、截图和坐标不会被删除，JSON 中额外保存 `logicalFields`，便于后续检测程序按业务字段而不是纯视觉行进行判断。
