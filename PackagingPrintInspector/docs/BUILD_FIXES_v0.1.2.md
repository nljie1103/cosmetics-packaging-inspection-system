# Build fixes v0.1.2

## 修复内容

1. 修复构建时因 `docs\使用指南.md` 在部分 Windows 解压环境中未正确还原而导致的 `MSB3030`。
   - 源文件改为 ASCII 路径 `docs\UserGuide.md`；
   - 发布输出仍链接为 `使用指南.md`，保持中文用户体验。
2. 更新 SkiaSharp 4.150 图像绘制调用，使用带 `SKSamplingOptions` 的 `DrawBitmap` 重载，消除已过时 API 警告。
3. 版本升级至 0.1.2。
