# Static validation v0.3.0

- All XAML files parse as XML.
- MainWindow routed event handlers referenced by XAML: 17; missing handlers: 0.
- MainWindow C# brace count is balanced.
- PreviewDragEnter/PreviewDragOver/PreviewDrop handlers are present.
- Root WPF surface has AllowDrop enabled.
- Multi-inspection tab handlers and workspace model are present.
- Version metadata is 0.3.0.

Note: final WPF compilation/runtime validation must be performed on Windows with .NET 10 by running `build-release.bat`.
