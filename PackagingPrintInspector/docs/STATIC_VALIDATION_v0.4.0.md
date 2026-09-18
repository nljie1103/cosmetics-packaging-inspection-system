# Static validation v0.4.4

- No developer-specific absolute model path remains in C#, BAT, PowerShell, csproj or installer source.
- “模型目录” uses `OpenFolderDialog` instead of asking for an arbitrary ONNX file.
- Selected model root is persisted in `%LOCALAPPDATA%\PackagingPrintInspector\preferences.json`.
- Release system embeds shared Det + Rec models into the self-contained publish payload.
- Portable ZIP and Inno Setup installer outputs are defined under `release`.
- Version metadata is 0.4.4.
