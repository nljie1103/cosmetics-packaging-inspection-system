# Static validation v0.1.6

Validation performed in the build workspace before packaging:

- Parsed all 9 XAML files as XML successfully.
- Verified all `Click`, `Closing`, `TextChanged`, and `SelectionChanged` handlers referenced by `MainWindow.xaml` exist in `MainWindow.xaml.cs`.
- Verified no duplicate `x:Name` values in `MainWindow.xaml`.
- Verified `CopyAllButton`, per-line copy handler, template-folder action, PNG file-location action, DPI width/alignment changes, and action subtitles are present.
- Verified old `OpenOutputFolder_Click` handler is no longer referenced.
- Verified project, installer, and build-script version metadata is 0.1.6.

The current execution container does not have the .NET SDK / Windows WPF runtime, so the Windows Release build cannot be re-run here. v0.1.6 is a UI/workflow delta on top of v0.1.5, whose preceding v0.1.4 code path was already successfully built and published on the user's Windows .NET 10.0.401 environment. Run `build-release.bat` on Windows to perform the authoritative compile/publish validation.
