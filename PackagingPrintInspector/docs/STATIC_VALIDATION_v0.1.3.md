# Static validation - v0.1.3

- All XAML files parse as XML.
- MainWindow event handler names were cross-checked against MainWindow.xaml.cs.
- Application icon assets exist as PNG + multi-size ICO.
- Version metadata updated to 0.1.3.
- Implicit TextBlock style no longer sets Foreground, preventing primary-button text override.
- Full-resolution color Mat load was removed from LocalizationService.
- History preview now reads the original image as grayscale before downscaling.
- App-level Dispatcher / Task / AppDomain exception logging added.

Final Windows compilation and runtime validation must be performed with `build-release.bat` because this container does not provide a Windows WPF build/runtime environment.
