# Current static validation

Current release: **v0.4.4**.

- No developer-specific absolute path is present in runtime/build code.
- Shared model discovery is structural and independent of drive letter, user name, or folder language.
- User-selected model root is persisted under LocalAppData.
- Release csproj accepts `SharedModelsRoot` and copies model payload into publish output.
- `build-release.bat` delegates to one Unicode-safe PowerShell release script.
- Self-contained publish, portable ZIP, and Inno Setup installer outputs are defined.
- Installer recursively packages the entire publish payload, including Models.
- XML/XAML/csproj files parse successfully in static validation.
