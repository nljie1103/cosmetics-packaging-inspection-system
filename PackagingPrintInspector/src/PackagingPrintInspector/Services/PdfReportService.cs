using SkiaSharp;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector.Services;

public sealed class PdfReportService
{
    private const float PageW = 595f;
    private const float PageH = 842f;
    private const float Margin = 42f;

    public string Generate(
        InspectionRecord record,
        string? annotatedSourcePath = null,
        string? annotatedAlignedPath = null,
        string? outputPath = null)
    {
        outputPath ??= Path.Combine(AppPaths.ReportsDirectory,
            $"Inspection_{record.Timestamp:yyyyMMdd_HHmmss}_{Sanitize(Path.GetFileNameWithoutExtension(record.SourceImageName))}_{record.Result}.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var output = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var document = SKDocument.CreatePdf(output);
        if (document is null) throw new InvalidOperationException("无法创建 PDF 报告。");

        using var normalTypeface = SKTypeface.FromFamilyName("Microsoft YaHei UI") ?? SKTypeface.Default;
        using var boldTypeface = SKTypeface.FromFamilyName("Microsoft YaHei UI", SKFontStyle.Bold) ?? SKTypeface.Default;

        using var titleFont = new SKFont(boldTypeface, 20);
        using var resultFont = new SKFont(boldTypeface, 24);
        using var headingFont = new SKFont(boldTypeface, 12);
        using var textFont = new SKFont(normalTypeface, 10);
        using var mutedFont = new SKFont(normalTypeface, 9);
        using var statusFont = new SKFont(boldTypeface, 10);

        using var titlePaint = NewPaint(SKColors.Black);
        using var headingPaint = NewPaint(SKColors.Black);
        using var textPaint = NewPaint(new SKColor(30, 41, 59));
        using var mutedPaint = NewPaint(new SKColor(100, 116, 139));
        using var linePaint = new SKPaint { Color = new SKColor(226, 232, 240), StrokeWidth = 1, IsAntialias = true };
        using var resultPaint = NewPaint(record.IsOk ? new SKColor(21, 128, 61) : new SKColor(185, 28, 28));

        // Page 1: summary + annotated source localization view.
        var canvas = document.BeginPage(PageW, PageH);
        var y = Margin;
        DrawText(canvas, "包装印刷质量检测报告", Margin, y, titleFont, titlePaint); y += 32;
        DrawText(canvas, $"检测结果：{record.Result}", Margin, y, resultFont, resultPaint); y += 34;
        DrawMeta(canvas, textFont, textPaint, ref y, "检测时间", record.TimestampText);
        DrawMeta(canvas, textFont, textPaint, ref y, "模板", record.TemplateName);
        DrawMeta(canvas, textFont, textPaint, ref y, "实拍图像", record.SourceImageName);
        DrawMeta(canvas, textFont, textPaint, ref y, "定位方法", $"{record.LocalizationMethod} / {record.LocalizationConfidence:P1}");
        DrawMeta(canvas, textFont, textPaint, ref y, "内容比对", $"{record.MatchedLineCount}/{record.TemplateLineCount} 项通过");
        DrawMeta(canvas, textFont, textPaint, ref y, "检测耗时", $"{record.ElapsedSeconds:F2} s");
        y += 8;

        if (!string.IsNullOrWhiteSpace(annotatedSourcePath) && File.Exists(annotatedSourcePath))
        {
            DrawText(canvas, "实拍图定位结果（蓝框=定位区域，红框=异常文字）", Margin, y + 12, headingFont, headingPaint); y += 22;
            y += DrawBitmap(canvas, annotatedSourcePath, Margin, y, PageW - Margin * 2, Math.Min(380, PageH - y - Margin)) + 10;
        }
        document.EndPage();

        // Page 2: rectified region with issue overlays. This fixes the previous report behavior where
        // aligned.png was embedded without the same red/blue overlays shown by the desktop UI.
        if (!string.IsNullOrWhiteSpace(annotatedAlignedPath) && File.Exists(annotatedAlignedPath))
        {
            canvas = document.BeginPage(PageW, PageH);
            y = Margin;
            DrawText(canvas, "定位并校正后的印刷区域", Margin, y, titleFont, titlePaint); y += 30;
            DrawText(canvas, "蓝框表示已定位/校正的模板边界；红框表示本次检测中的异常 OCR 区域。", Margin, y, mutedFont, mutedPaint); y += 18;
            DrawBitmap(canvas, annotatedAlignedPath, Margin, y, PageW - Margin * 2, PageH - y - Margin);
            document.EndPage();
        }

        // Detail pages.
        var rows = record.Comparisons.OrderBy(x => x.Index).ToList();
        var index = 0;
        while (index < rows.Count)
        {
            canvas = document.BeginPage(PageW, PageH);
            y = Margin;
            DrawText(canvas, "逐项文字比对明细", Margin, y, titleFont, titlePaint); y += 28;
            DrawTableHeader(canvas, headingFont, headingPaint, linePaint, y); y += 28;

            while (index < rows.Count && y < PageH - 70)
            {
                var row = rows[index++];
                var statusColor = row.IsMatch ? new SKColor(21, 128, 61) : new SKColor(185, 28, 28);
                using var statusPaint = NewPaint(statusColor);

                DrawText(canvas, row.Index.ToString("000"), Margin + 4, y + 15, textFont, textPaint);
                DrawClippedText(canvas, row.TemplateText, Margin + 42, y + 15, 178, textFont, textPaint);
                DrawClippedText(canvas, row.ActualText, Margin + 225, y + 15, 178, textFont, textPaint);
                DrawText(canvas, row.SimilarityText, Margin + 410, y + 15, textFont, textPaint);
                DrawText(canvas, row.Status, Margin + 475, y + 15, statusFont, statusPaint);
                y += 27;
                canvas.DrawLine(Margin, y, PageW - Margin, y, linePaint);
                if (!row.IsMatch)
                {
                    var reason = row.ComparisonKind == "unexpected_text"
                        ? "差异：实拍图出现模板未定义的额外文字"
                        : row.ComparisonKind == "reference_value"
                            ? "差异：参考区域定义的标准值与实拍 OCR 不一致"
                            : "差异：模板与实拍 OCR 内容不一致";
                    DrawText(canvas, reason, Margin + 42, y + 13, mutedFont, mutedPaint);
                    y += 19;
                }
            }
            document.EndPage();
        }

        document.Close();
        return outputPath;
    }

    private static float DrawBitmap(SKCanvas canvas, string path, float x, float y, float maxW, float maxH)
    {
        using var bitmap = SKBitmap.Decode(path);
        if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0) return 0;
        var scale = Math.Min(maxW / bitmap.Width, maxH / bitmap.Height);
        scale = Math.Min(scale, 1f);
        var w = bitmap.Width * scale;
        var h = bitmap.Height * scale;
        canvas.DrawBitmap(bitmap, new SKRect(x, y, x + w, y + h),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), null);
        return h;
    }

    private static SKPaint NewPaint(SKColor color)
        => new() { Color = color, IsAntialias = true };

    private static void DrawText(SKCanvas canvas, string text, float x, float y, SKFont font, SKPaint paint)
        => canvas.DrawText(text ?? string.Empty, x, y, SKTextAlign.Left, font, paint);

    private static void DrawMeta(SKCanvas canvas, SKFont font, SKPaint paint, ref float y, string label, string value)
    {
        DrawText(canvas, $"{label}：{value}", Margin, y, font, paint);
        y += 19;
    }

    private static void DrawTableHeader(SKCanvas canvas, SKFont font, SKPaint paint, SKPaint line, float y)
    {
        DrawText(canvas, "序号", Margin + 4, y + 15, font, paint);
        DrawText(canvas, "模板/标准", Margin + 42, y + 15, font, paint);
        DrawText(canvas, "实拍识别", Margin + 225, y + 15, font, paint);
        DrawText(canvas, "相似度", Margin + 410, y + 15, font, paint);
        DrawText(canvas, "结果", Margin + 475, y + 15, font, paint);
        canvas.DrawLine(Margin, y + 27, PageW - Margin, y + 27, line);
    }

    private static void DrawClippedText(SKCanvas canvas, string text, float x, float y, float maxWidth, SKFont font, SKPaint paint)
    {
        var value = text ?? string.Empty;
        while (value.Length > 1 && font.MeasureText(value, paint) > maxWidth)
        {
            var trimCount = value.EndsWith('…') ? 2 : 1;
            var baseText = value.EndsWith('…') ? value[..^1] : value;
            baseText = baseText.Length > trimCount ? baseText[..^trimCount] : string.Empty;
            value = baseText + "…";
        }
        DrawText(canvas, value, x, y, font, paint);
    }

    private static string Sanitize(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "image" : value;
    }
}
