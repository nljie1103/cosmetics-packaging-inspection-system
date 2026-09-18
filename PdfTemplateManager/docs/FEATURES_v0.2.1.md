# PdfTemplateManager v0.2.1 - Icon Refresh

- Replaced application icon across all app surfaces with the user-selected PDF OCR icon.
- Updated WPF window icon, EXE icon resource, and Inno Setup installer icon to use the same asset.

# v0.2.0 Multi-PDF workspace

## Added

- Multi-select PDF open dialog.
- Drag one or more PDFs into the main window.
- Horizontal document tab bar similar to a browser.
- Independent state per PDF: current page, ROI, DPI, zoom, OCR result, ROI render cache, and saved/unsaved template status.
- Close individual PDF tabs; unsaved OCR results trigger a warning.
- Reopening an already-open path activates the existing tab rather than creating a duplicate.

## Page controls

The `‹ 1 / N ›` controls are for pages inside the currently active PDF. They remain disabled for one-page PDFs. The PDF tabs above the toolbar switch between different PDF files.

## Drag and drop

Drop one or many `.pdf` files anywhere over the application. Non-PDF files are ignored. A drop overlay confirms that the files will be opened as separate tabs.
