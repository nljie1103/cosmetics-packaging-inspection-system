# Build fixes in v0.1.3

This revision addresses the compiler diagnostics reported from the Windows .NET 10 build of v0.1.2.

- Added explicit `GlobalUsings.cs` for `System.IO`, LINQ, collections, threading and common BCL namespaces. This avoids relying on implicit-usings propagation in the WPF temporary XAML compilation project.
- Replaced ONNX `Dimensions.Count` checks with `Dimensions.Length`, matching the actual array/span API exposed by current ONNX Runtime types.
- Rewrote YAML quoted-string unescaping as explicit string assignments to avoid ambiguous/chained binding diagnostics.
- Bumped application/build version to 0.1.3.

Run `build-release.bat` again and retain the full output if a later-stage API mismatch appears.
