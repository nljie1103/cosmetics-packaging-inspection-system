# Static validation v0.1.7

Changes checked in this environment:

- OCR line screenshot naming is assigned only when a screenshot payload exists.
- Saved line PNGs use sanitized OCR text rather than `line_###.png`.
- Windows-invalid filename characters are mapped to full-width equivalents.
- Duplicate recognized text receives deterministic `(2)`, `(3)`, ... suffixes.
- Windows reserved device names are protected.
- Filename stems are capped at 80 characters to reduce path-length problems.
- `result.json` receives the same relative path that is actually written to disk.
- Application, installer, and release-builder metadata is 0.1.7.

The current container does not provide the Windows WPF/.NET SDK runtime, so the authoritative compile/publish test remains `build-release.bat` on Windows.
