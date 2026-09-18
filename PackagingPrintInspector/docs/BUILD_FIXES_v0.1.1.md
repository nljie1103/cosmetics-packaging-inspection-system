# PackagingPrintInspector v0.1.1 build fixes

- Replaced unsupported `OpenCvSharp.Size.Zero` with an explicit empty `OpenCvSharp.Size`.
- Wrapped `Point2f[]` arrays with `InputArray.Create(...)` before calling `Cv2.FindHomography`.
- Updated the PDF report renderer for SkiaSharp 4.150: text rendering now uses `SKFont` + `SKPaint`, and width measurement uses `SKFont.MeasureText`.
- Cached the homography mask row count to avoid repeated native property calls.
- Version bumped to 0.1.1.
