# UI / workflow improvements v0.1.6

This release is based on the working v0.1.5 OCR pipeline and focuses on operator workflow.

## OCR copy actions

- Every OCR row has a copy icon that copies only the recognized text for that row.
- `复制全部` copies all recognized lines separated by newlines, preserving the OCR list order.
- Clipboard actions do not modify the OCR result or template JSON.

## Export vs template save

- `导出高清区域` is explicitly labeled `仅保存 PNG`. It uses a user-selected path and does not create JSON or line crops.
- After PNG export, the confirmation dialog can reveal the actual file in Windows Explorer.
- `保存模板` is explicitly labeled `JSON + 逐行截图`. It writes the formal package under the application template output directory.
- The lower-right folder action is renamed to `打开模板目录` to avoid implying that manually exported PNGs live there.

## DPI input

The custom WPF TextBox template previously used vertical padding on `PART_ContentHost`, which could clip the centered `600` text at some Windows DPI/scaling combinations. v0.1.6 uses horizontal-only content-host padding, a wider DPI field, and explicit text alignment.
