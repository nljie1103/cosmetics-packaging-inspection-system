<div align="center">

# 🧴 化妆品外包装印刷质量检测系统

**Cosmetics Packaging Inspection System**

基于 **C# / .NET 10 / WPF** 的 Windows 桌面检测工具套件，包含 **PDF 印刷模板管理器** 与 **印刷质量检测器** 两个独立程序。

**当前统一版本：v0.5.0** · **Windows 10/11** · **.NET 10** · **PaddleOCR / ONNX Runtime**

[📦 版本下载](https://github.com/nljie1103/cosmetics-packaging-inspection-system/releases) · [🏷️ 历史版本](https://github.com/nljie1103/cosmetics-packaging-inspection-system/tags) · [🛠️ 构建说明](docs/BUILD_AND_TEST.md)

</div>

---

## ✨ 系统功能

| 软件或模块 | 主要功能 |
| :--- | :--- |
| PDF 印刷模板管理器 | 打开设计稿 PDF、预览页面、绘制检测 ROI、进行 OCR、人工校对标准文字、保存多区域模板 |
| 印刷质量检测器 | 加载标准模板与待检包装图，执行图像定位、OCR 文本对比、检测结果标注和报告导出 |
| 多任务工作区 | 两个软件均支持多标签工作，较新版本增加后台 OCR / 检测队列，避免阻塞其他任务 |
| OCR 模型 | 通过共享模型目录加载 PP-OCR Det/Rec ONNX 模型，支持自定义模型位置和部署检查 |
| 结果归档 | 检测历史、标注图、PDF 报告及诊断信息随对应版本提供 |
| 发布工具 | 随源码提供 Windows 构建脚本及 Inno Setup 安装器工程 |

## 🔍 双软件工作流程

1. **PDF 模板管理器**：打开外包装印刷设计稿，选择视觉模板区域及参考文字区域。
2. 运行 OCR 并检查识别结果，必要时人工修改标准文字或合并逻辑字段。
3. 保存模板数据（包含需要的 ROI、文本及字段信息）。
4. **质量检测器**：载入模板与待检图像，执行定位、文本识别和质量比对。
5. 检查 OK / NG、可疑文字位置及标注图，导出检测记录或 PDF 报告。

**质量判断须在真实测试样本上验收。** 工程源码存在不代表模型精度、误检率或生产现场稳定性已经通过最终验收。

## 📥 下载与安装

通过 [Releases](https://github.com/nljie1103/cosmetics-packaging-inspection-system/releases) 获取对应历史版本的 **真实源码 ZIP**。早期模板管理器和检测器分别维护独立版本；自 v0.4.0 起提供统一双软件源码包。

| 阶段 | Tag 格式 | 交付内容 |
| :--- | :--- | :--- |
| 独立开发 | `template-v0.x.x` | PDF 模板管理器原始源码 |
| 独立开发 | `inspector-v0.x.x` | 印刷检测器原始源码 |
| 统一版本 | `v0.4.0` ～ `v0.5.0` | 整套系统源码及两个独立工程 ZIP |
| 共享资源备份 | `resources-2026-10-12` | 原始模型、样本 ZIP 备份；可直接在仓库根目录访问展开后的 `模型/` 和 `testcases/` |

**注意：** Release 内多数文件为**源码 ZIP，不是已编译的 EXE/MSI 安装程序**。需在 Windows 中构建，或按照原工程的安装器脚本自行打包。

## 🧰 运行与开发环境

| 组件 | 用途 |
| :--- | :--- |
| Windows 10 / 11 | WPF 界面与构建环境 |
| .NET 10 SDK | 还原、编译两个桌面程序 |
| ONNX Runtime / OpenCV 相关 NuGet 依赖 | OCR 推理、图像变换与检测流程，以对应源码项目为准 |
| PP-OCR Det / Rec 模型 | 文字检测与识别；存放于共享模型目录 |
| Inno Setup | 按原工程生成 Windows 安装程序时使用（可选） |

在 Windows PowerShell 中执行：

```powershell
dotnet --info
dotnet restore .\PdfTemplateManager\PdfTemplateManager.sln
dotnet build .\PdfTemplateManager\PdfTemplateManager.sln -c Release
dotnet restore .\PackagingPrintInspector\PackagingPrintInspector.sln
dotnet build .\PackagingPrintInspector\PackagingPrintInspector.sln -c Release
```

正式发布前请在目标 Windows 环境完成实际编译、OCR 模型加载、PDF 模板导入、检测和报告导出测试。

## 📁 项目结构

```text
cosmetics-packaging-inspection-system/
├── PdfTemplateManager/       # PDF 印刷模板管理器（独立 WPF 工程）
│   ├── PdfTemplateManager.sln
│   ├── src/                   # 界面、OCR、模板编辑与数据模型
│   ├── docs/                  # 功能、测试和更新说明
│   └── installer/             # Windows 安装器配置
├── PackagingPrintInspector/  # 印刷质量检测器（独立 WPF 工程）
│   ├── PackagingPrintInspector.sln
│   ├── src/                   # 图像、比对、报告与历史记录
│   ├── docs/                  # 版本与使用说明
│   └── installer/             # Windows 安装器配置
├── 模型/                     # 两套共享 OCR 模型；ONNX 使用 Git LFS
│   ├── det-medium/
│   └── rec-medium/
├── testcases/                # 原始测试图像与 PDF，BMP 使用 Git LFS
│   ├── real/
│   └── template/
├── SystemFiles/              # 原历史系统文件与模型占位说明
├── docs/                     # 历史版本映射、构建与授权审计
├── README.md                 # 本项目主页
└── CHANGELOG.md              # 逐版本真实变更与证据索引
```

## 🔄 版本演进

| 阶段 | 主要变化 |
| :--- | :--- |
| 模板管理器 v0.1–v0.2 | PDF 浏览、ROI 选取、OCR 识别与结果复制、多 PDF 标签工作区 |
| 检测器 v0.1–v0.2 | 检测与 PDF 报告、历史记录、多区域模板 JSON v2 兼容 |
| v0.3 系列 | 多区域模板和逻辑字段合并；检测器支持多任务标签与拖放 |
| v0.4 系列 | 两套软件统一发布，模型目录自动发现、中文路径构建兼容、人工确认标准文字及后台任务队列 |
| v0.5.0 | 修复模板引导 OCR 覆盖自由 OCR，导致表格场景批量假 NG 的回归 |

更多信息参见 [CHANGELOG.md](CHANGELOG.md)、[历史版本映射](docs/VERSION_MATRIX.md) 和每个原始源码包自带的技术文档。

## 🔒 模型、样本与版权

模型与测试样本按原始目录存于仓库根目录 `模型/` 和 `testcases/`；其中 ONNX 与大尺寸 BMP 通过 **Git LFS** 存储。克隆后需运行 `git lfs pull` 才能取得大文件原件。`resources-2026-10-12` Release 保留原始 ZIP 作为备份。请遵守模型和客户设计稿的授权范围，勿将仓库或附件设为公开下载。

原工程没有能够核实的顶层开放许可证，**不可擅自宣称 MIT、GPL 等开放授权**。详细限制见 [DATA_LICENSE.md](docs/DATA_LICENSE.md)。

---

<div align="center">

**九流网络 · Jiuliu Network**

[版本下载](https://github.com/nljie1103/cosmetics-packaging-inspection-system/releases) · [提交记录](https://github.com/nljie1103/cosmetics-packaging-inspection-system/commits/main)

</div>
