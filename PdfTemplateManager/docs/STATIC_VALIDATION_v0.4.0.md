# Static validation v0.4.2

- No developer-specific absolute model path remains in C#, BAT, PowerShell, csproj or installer source.
- Model selection is persisted in `%LOCALAPPDATA%\PdfTemplateManager\preferences.json`.
- Runtime model search prioritizes remembered path, packaged `Models`, then clean-workspace shared models.
- Release build accepts an external shared model root and embeds it under `publish\Models`.
- Release system keeps `publish`, creates a portable ZIP, and can compile an Inno Setup installer.
- Version metadata is 0.4.2.
