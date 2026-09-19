# PackagingPrintInspector v0.3.0

## Multi-task inspection workspace

- Chrome-like task tabs at the top of the window.
- Each tab is an independent inspection task with its own template, source image, localization, comparison results, and history/report state.
- Multi-select source images from the Windows file picker.
- Drag one or many source images directly from Explorer.
- Drag a template package folder/result.json onto the current task.
- Drag a template and multiple images together to create multiple tasks using the same template.
- Hover a truncated tab to see the complete source file name.

## Drag/drop reliability

The main window and root drop surface accept file drops through PreviewDrag/PreviewDrop routing, preventing nested WPF controls from swallowing the drop event.
