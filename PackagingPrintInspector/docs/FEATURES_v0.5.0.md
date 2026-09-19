# PackagingPrintInspector v0.5.0

- OCR 比对采用 Hybrid 策略：自由 Det+Rec 为主，模板引导 Rec 只作保守兜底。
- 修复表格线进入模板引导裁图后造成 `144 PCS -> 144DCS`、`20290710 -> 1` 等假 NG。
- 保留小屏滚动、后台检测队列与检测期间标签切换。
