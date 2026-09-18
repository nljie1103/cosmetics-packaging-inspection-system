# Static validation v0.2.0

Performed in the build sandbox (no Windows/.NET SDK available here):

- All XAML files parse as XML.
- All MainWindow XAML event-handler names resolve to methods in `MainWindow.xaml.cs`.
- All PdfViewerControl XAML event-handler names resolve to methods in `PdfViewerControl.xaml.cs`.
- New multi-document model `PdfWorkspaceTab` stores page, ROI, OCR result, DPI, zoom, cache and saved state independently per PDF.
- Open dialog is configured with `Multiselect = true`.
- Window drag-and-drop filters for `.pdf` and accepts multiple files.
- Duplicate PDF paths are de-duplicated and activate the existing tab.
- Empty-state primary button uses an explicit foreground-bound TextBlock, fixing the invisible text issue.
- Project icon was replaced by the project-specific PDF/OCR/template icon and regenerated as multi-size ICO.
- Project / installer / release builder metadata is 0.2.0.

Windows validation still required:

1. Run `build-release.bat`.
2. Verify Release build and self-contained publish.
3. Open 2–3 PDFs via multi-select and drag/drop.
4. Perform OCR in different tabs and switch repeatedly; confirm ROI/OCR/DPI/zoom restore independently.
5. Close a tab with unsaved OCR results and verify warning.
6. Verify one-page PDF page arrows stay disabled and a multi-page PDF enables them.
