# PdfTemplateManager v0.4.9

## Background tab workflow

- OCR belongs to the PDF tab that launched it.
- The running tab is locked to keep ROI/page state stable, but the top PDF tab strip remains enabled.
- Users can switch to another PDF, review it, select ROI regions, open additional PDFs, and queue another OCR job.
- OCR jobs are serialized through a `SemaphoreSlim` so one shared PP-OCRv6 session is never replaced or overcommitted.
- A `处理中` badge is shown on a running/queued tab; background errors are surfaced as an `错误` badge.
