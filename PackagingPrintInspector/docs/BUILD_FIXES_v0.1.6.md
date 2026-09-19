# v0.1.6 runtime fix

This release fixes a runtime WPF binding failure that could produce an unlimited chain of error dialogs after an inspection completed.

## Root cause

`Run.Text` in the comparison list bound to the read-only computed property `LineComparison.SimilarityText`. WPF attempted a source update for that binding in this context and raised an `InvalidOperationException` stating that a read-only property cannot be used with TwoWay/OneWayToSource. The global dispatcher exception handler then displayed a modal `MessageBox`; rendering the underlying view could retrigger the same binding error, producing recursive dialogs and eventually terminating the UI.

## Fixes

- All comparison display bindings are explicitly `Mode=OneWay`, including `SimilarityText`.
- History-window computed/display properties are also explicitly `Mode=OneWay`.
- Dispatcher exceptions are marked handled before any UI is shown.
- Binding exceptions are logged silently instead of showing modal dialogs.
- Unexpected dispatcher exceptions can show at most one modal dialog per process, preventing recursive popup storms.

The inspection algorithm, template format, OCR pipeline, directory-memory feature, and history format are unchanged.
