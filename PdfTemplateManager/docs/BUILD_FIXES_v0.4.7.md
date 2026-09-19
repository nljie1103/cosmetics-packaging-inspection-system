# Runtime fixes v0.4.7

- Fixed the OCR result list binding for the read-only `OcrLine.EffectiveText` property by explicitly using `Mode=OneWay`.
- Hardened the WPF dispatcher exception handler so binding exceptions cannot recursively open unlimited modal error dialogs.
- The standard-text correction workflow introduced in v0.4.5 is preserved.
- Release/build model discovery from v0.4.6 is preserved.
