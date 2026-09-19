# Build fixes v0.1.4

Observed on .NET SDK 10.0.401:

- Release build succeeded.
- `dotnet publish -r win-x64 --self-contained true --no-restore` failed with NETSDK1112 because the previous restore did not include RID-specific runtime packs.

Fix:

```bat
dotnet restore "src\PdfTemplateManager\PdfTemplateManager.csproj" -r win-x64 /p:SelfContained=true
```

The publish step can then keep `--no-restore`.
