# v0.2.0 - multi-region template compatibility and report annotation

- Reads PDF Template Manager JSON v2.0 `regions`, `allLines`, and `logicalFields`.
- Keeps `visual_template` as the image-localization template.
- Parses `reference_text` key/value lines such as `生产日期：20260711` as required expected values.
- Reference notes without a key/value separator are informational and do not create false NG results.
- Treats trailing decorative separators as OCR-equivalent for fixed labels (e.g. `箱数` vs `箱数/`).
- History now writes annotated source and aligned images.
- PDF report embeds localization/issue overlays instead of the raw unannotated aligned image.
