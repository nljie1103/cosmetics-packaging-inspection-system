# Static validation v0.3.0

The current environment does not include the Windows .NET 10 WPF SDK, so the final Windows build must still be run with `build-release.bat` on the target machine.

Static checks completed:

- All project XAML files parse as XML.
- All XAML event-handler names resolve to methods in their corresponding code-behind files.
- No stale single-ROI cache members remain after the multi-region refactor.
- Project, installer and release-builder metadata were updated to 0.3.0.
- App icon PNG has a transparent outer canvas and ICO was rebuilt with 16/24/32/48/64/96/128/256 sizes.
- Template package JSON remains backward-compatible at root (`region`, `image`, `lines`) and adds v2.0 fields (`regions`, `allLines`, `logicalFields`).

Windows acceptance checks:

1. Normal left-drag creates Region 1 (blue, visual template).
2. Ctrl + left-drag appends Region 2+ (orange, reference text).
3. Delete removes the most recently added region.
4. OCR recognizes all selected regions and marks each result with its region role.
5. Ctrl-select `箱数/` and `重量`, choose `合并字段`, edit to `箱数/重量`, and verify the logical-field badge appears.
6. Save template and confirm `roi.png`, `regions/`, `lines/`, and JSON v2.0 are produced.
7. Reopen/switch PDF tabs and confirm each tab preserves its own multi-region selections, OCR result and logical fields.
8. Confirm EXE/window/installer icons render without the previous large white square border.
