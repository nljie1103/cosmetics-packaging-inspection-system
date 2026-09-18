# Packaging Print Inspector v0.1.3

包装印刷质量检测软件，与 `PDF Template Manager` 配套使用。

## 当前实现

- 读取模板管理软件导出的模板包（`result.json + roi.png`）；
- 读取 BMP / PNG / JPG / TIFF 实拍图；
- 大图预览、滚轮缩放、中键/空格拖拽；
- 自动标签定位：
  - 亮区/矩形轮廓定位；
  - ORB 特征匹配 + RANSAC Homography；
  - 自动选择更可靠的定位结果；
- 透视校正到模板坐标系；
- 本地 PP-OCRv6 Det + Rec ONNX 推理；
- 模板行与实拍 OCR 行结合文本与几何位置匹配；
- OK / NG 大结果显示；
- NG 文字区域红框显示；
- 检测历史持久化；
- 历史图片缩放/拖拽浏览；
- PDF 检测报告；
- 文件拖拽；
- .NET 10 / WPF / win-x64 self-contained；
- Inno Setup 安装脚本；
- 单一 `build-release.bat` 一键构建。

## 技术栈

- C# / .NET 10 / WPF
- OpenCvSharp4
- Microsoft.ML.OnnxRuntime
- PP-OCRv6 medium Det / Rec
- Clipper2
- SkiaSharp（PDF 报告）

## 定位策略说明

v0.1.0 并不假设标签永远在固定坐标。

第一路径针对当前工业扫描图常见的“暗背景 + 亮标签”寻找大矩形区域；第二路径使用 ORB 特征和 Homography 处理平移、轻微旋转、缩放和透视变化。检测成功后，实拍标签会被 WarpPerspective 到标准模板坐标系，再运行 OCR。

这部分是第二个软件最需要用真实企业样本继续标定的模块。后续版本可根据老师提供的更多 BMP 调整定位权重、候选筛选和 OCR 容错阈值。

## 数据目录

- `Models`：PP-OCRv6 模型
- `history`：每次检测记录、预览图、校正 ROI、record.json
- `reports`：默认 PDF 报告目录
- `logs`：运行日志
- `publish`：最终可直接运行程序
- `installer/Output`：Inno Setup 安装包



## v0.1.3

- 修复主按钮文字与按钮底色接近导致不可见的问题；
- 针对 8192×12000 大 BMP 降低 OpenCV 峰值内存；
- 增加定位四边形安全校验与全局异常日志；
- UI 改为独立的青绿色质检控制台布局，与模板管理软件视觉区分；
- 更换为独立的包装质检应用图标；
- 明确模板包由 result.json（文字/坐标）和 roi.png（视觉定位模板）共同组成。
