# PackagingPrintInspector v0.4.9

## Background inspection tabs

- Detection is now owned by the tab that launched it instead of globally locking the window.
- While one task is locating/OCR/comparing/saving history, the user may switch tabs and continue preparing another task.
- A second detection request may be queued; the app intentionally runs one full inspection pipeline at a time to prevent large-image OpenCV + ONNX memory spikes.
- The running/queued tab displays `处理中`, updates its progress text independently, and cannot be closed or edited until the run finishes.
- Completion updates that tab's OK/NG badge even when another tab is active.
