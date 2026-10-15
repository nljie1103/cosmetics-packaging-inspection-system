> 历史开发阶段记录：本页反映旧版交付时的资源状况。最新 main 的模型和样本已归档于仓库根目录；参见 `../../docs/RESOURCE_ASSETS.md`。

# RESOURCE_INVENTORY

## 本次开发环境实际可见资源

- 已包含测试 PDF：
  - `samples/221-2604034-62076-HYNTOOR黑兔底妆提亮液外箱贴标稿2026.7.9.pdf`
- 用户已展示但未把原始大模型文件上传到本开发容器：
  - `PP-OCRv6_medium_det`
  - `PP-OCRv6_medium_rec`
  - `PP-DocLayoutV3`
  - `PP-LCNet_x1_0_doc_ori`
  - `PP-LCNet_x1_0_textline_ori`
  - `UVDoc`
  - `det-medium`
  - `rec-medium`
  - `paddle-models-onnx`
- 用户本机资源目录：
  - `<项目总目录或共享模型目录>`

## 模型兼容策略

`OcrModelResolver` 不写死一个具体 ONNX 文件名，而会递归查找 `.onnx` 并按路径特征识别 Det / Rec，同时排除 doc orientation、textline orientation、layout 和 UVDoc。

支持的典型目录名包括：

- `PP-OCRv6_medium_det`
- `PP-OCRv6_medium_rec`
- `det-medium`
- `rec-medium`
- `paddle-models-onnx`

Recognition 字典按以下优先来源读取：

1. Rec 模型自身 `inference.json / inference.yml / inference.yaml` 中的 `character_dict`
2. Rec 模型目录或 Det/Rec 公共父目录中的 `*ppocrv6*dict*.txt` / `*keys*.txt`

## 公开模型配置作为开发基准

PP-OCRv6 medium Det 的公开 inference 配置包含：

- DB threshold: 0.20
- box threshold: 0.45
- max candidates: 3000
- unclip ratio: 1.40
- Normalize mean: 0.485 / 0.456 / 0.406
- Normalize std: 0.229 / 0.224 / 0.225
- input color mode: BGR

PP-OCRv6 medium Rec 的公开 inference 配置包含：

- color mode: BGR
- recognition nominal image shape: `[3, 48, 320]`
- CTCLabelDecode
- `character_dict`
- 动态部署配置允许更长文本行

最终以用户本机老师实际 ONNX metadata 和配套配置为准。

## ONNX metadata

由于本次会话没有上传老师的 ONNX 文件，本开发环境不能诚实填写其真实 input/output name 和 shape。

应用运行时会通过 ONNX Runtime 直接读取模型 InputMetadata / OutputMetadata，并依据真实 shape 处理固定/动态尺寸。

模型装入后日志会记录 Det / Rec 模型路径和输入 metadata 摘要。

## .NET 构建环境状态

当前生成项目的执行容器中没有安装 `dotnet` 命令，尝试获取临时 SDK 也未成功，因此本次交付 **不能声称已在此容器完成 dotnet build**。

项目提供 `build-release.bat`，用户的 Windows 机器已有/准备安装老师给的 `.NET SDK 10.0.401` 后，可直接完成 restore、Release build 和 self-contained publish。
