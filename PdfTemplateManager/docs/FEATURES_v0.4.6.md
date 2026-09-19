# PdfTemplateManager v0.4.7

## OCR 标准文字校对

每条 OCR 结果同时保留：

- `text`：PP-OCRv6 原始识别结果，永久保留用于追溯。
- `standardText`：人工确认后的检测标准；默认等于 OCR 原文，可通过“校对”修改。

保存模板后 JSON 版本为 2.1。检测软件优先使用 `standardText`，旧模板没有该字段时自动回退到 `text`。

## OCR 裁剪稳定性

识别截图在检测框周围增加小幅安全边距，降低紧贴字符边缘时漏字/错字的概率。
