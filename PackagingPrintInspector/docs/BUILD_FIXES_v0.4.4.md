# v0.4.4 build/release fixes

- Fixed Inno Setup 6.7.x installer compilation when `Languages\ChineseSimplified.isl` is not installed with Inno Setup.
- The build now first uses a compiler-provided Simplified Chinese language file when present.
- Otherwise it downloads and caches a project-local `installer\languages\ChineseSimplified.isl`.
- If the translation cannot be downloaded, installer creation falls back to Inno Setup's built-in English messages instead of failing.
- Portable ZIP creation is unchanged and remains independent of Inno Setup.
- Version advanced to 0.4.4.
