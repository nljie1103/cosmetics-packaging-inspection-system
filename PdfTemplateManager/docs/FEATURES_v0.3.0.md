# PDF Template Manager v0.3.0

## Multi-region templates

- Left-drag: create/replace Region 1, the primary `visual_template`.
- Ctrl + left-drag: append `reference_text` regions.
- Delete: remove the most recently added ROI.
- OCR runs PP-OCRv6 over every ROI and keeps page-normalized polygons for each line.

## Logical fields

OCR lines remain raw and immutable as evidence. Users can Ctrl-select multiple OCR rows and merge them into a corrected logical field. This is intended for layout-driven wrapping such as `箱数/` + `重量` = `箱数/重量`.

## Template JSON v2.0

The package keeps legacy `region`, `image`, and `lines` for compatibility. New consumers should use:

- `regions`: all ROI definitions, role, image path, and per-region OCR lines.
- `allLines`: all raw OCR lines from all regions.
- `logicalFields`: user-defined field groups referencing raw line indexes.

Region 1 remains `roi.png` and is intended for visual localization in the inspection program.
