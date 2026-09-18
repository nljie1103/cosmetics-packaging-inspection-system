# v0.4.4 Build fixes

- Fixed model discovery so the release script only accepts a real immediate Det/Rec bundle instead of recursively treating a parent source-code folder as a model root.
- The build now resolves Det and Rec directories separately and publishes only those two model folders.
- Added deterministic WPF XAML item declarations for `App.xaml`, `MainWindow.xaml`, `PdfViewerControl.xaml`, `LogicalFieldDialog.xaml`, styles and theme resources. This restores generated `InitializeComponent` and `x:Name` fields on Windows builds.
- The release script deletes stale `bin`/`obj` before restore/build to prevent old generated XAML artifacts from affecting the result.
- Shared model directory lookup now explicitly supports the workspace-root `模型` folder and remains relocatable.
