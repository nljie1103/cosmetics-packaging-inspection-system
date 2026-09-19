# Runtime/UI fixes v0.1.5

This release addresses the first real Windows UI smoke-test findings from v0.1.4.

## Fixed

1. Primary button labels were invisible because the custom WPF Button ControlTemplate did not forward the Button Foreground to the ContentPresenter.
2. Disabled primary actions now use a neutral disabled surface and muted readable text.
3. The status bar no longer stays on `正在打开 PDF…` after the PDF has finished opening.
4. The UI now explicitly explains that Export/OCR remain disabled until a valid ROI is drawn with the left mouse button.
5. Added EXE/window application icon and toolbar vector icons.

## Expected workflow

Open PDF -> left-drag ROI -> Export/OCR enabled -> OCR -> Save Template enabled.
