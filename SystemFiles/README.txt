化妆品外包装印刷质量检测软件系统 v0.5.0

目录：
- PDF印刷模板管理软件\PdfTemplateManager-v0.5.0
- 实时印刷质量检测软件\PackagingPrintInspector-v0.5.0
- 模型\  （开发阶段共享 PP-OCRv6 Det + Rec）

v0.5.0 关键调整：
1. 两个软件耗时 OCR/检测期间仍可切换顶部标签继续工作。
2. PDF 模板工具的“校对标准文字”窗口可缩放/滚动，“保存校对”使用高对比度白色文字。
3. 检测软件不再让模板坐标引导 OCR 无条件覆盖自由 OCR；引导 OCR 仅作为缺失/裁字场景的保守兜底。
4. 发布系统继续生成 publish、portable ZIP 和 Inno Setup 安装程序。
