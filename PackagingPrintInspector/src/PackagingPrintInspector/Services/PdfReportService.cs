using SkiaSharp;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector.Services;

public sealed class PdfReportService
{
    private const float PageW = 595f;
    private const float PageH = 842f;
    private const float Margin = 42f;

    public string Generate(InspectionRecord record, string? alignedImagePath = null, string? outputPath = null)
    {
        outputPath ??= Path.Combine(AppPaths.ReportsDirectory,
            $"Inspection_{record.Timestamp:yyyyMMdd_HHmmss}_{Sanitize(Path.GetFileNameWithoutExtension(record.SourceImageName))}_{record.Result}.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var output = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var document = SKDocument.CreatePdf(output);
        if (document is null) throw new InvalidOperationException("无法创建 PDF 报告。");

        using var normalTypeface = SKTypeface.FromFamilyName("Microsoft YaHei UI") ?? SKTypeface.Default;
        using var boldTypeface = SKTypeface.FromFamilyName("Microsoft YaHei UI", SKFontStyle.Bold) ?? SKTypeface.Default;
        using var titlePaint = NewTextPaint(boldTypeface, 20, SKColors.Black);
        using var headingPaint = NewTextPaint(boldTypeface, 12, SKColors.Black);
        using var textPaint = NewTextPaint(normalTypeface, 10, new SKColor(30, 41, 59));
        using var mutedPaint = NewTextPaint(normalTypeface, 9, new SKColor(100, 116, 139));
        using var linePaint = new SKPaint { Color = new SKColor(226, 232, 240), StrokeWidth = 1, IsAntialias = true };

        var canvas = document.BeginPage(PageW, PageH);
        var y = Margin;
        canvas.DrawText("包装印刷质量检测报告", Margin, y, titlePaint); y += 32;
        canvas.DrawText($"检测结果：{record.Result}", Margin, y, NewTextPaint(boldTypeface, 24, record.IsOk ? new SKColor(21,128,61) : new SKColor(185,28,28))); y += 34;
        DrawMeta(canvas, textPaint, ref y, "检测时间", record.TimestampText);
        DrawMeta(canvas, textPaint, ref y, "模板", record.TemplateName);
        DrawMeta(canvas, textPaint, ref y, "实拍图像", record.SourceImageName);
        DrawMeta(canvas, textPaint, ref y, "定位方法", $"{record.LocalizationMethod} / {record.LocalizationConfidence:P1}");
        DrawMeta(canvas, textPaint, ref y, "文字比对", $"{record.MatchedLineCount}/{record.TemplateLineCount} 行通过");
        DrawMeta(canvas, textPaint, ref y, "检测耗时", $"{record.ElapsedSeconds:F2} s");
        y += 8;

        if (!string.IsNullOrWhiteSpace(alignedImagePath) && File.Exists(alignedImagePath))
        {
            using var bitmap = SKBitmap.Decode(alignedImagePath);
            if (bitmap is not null)
            {
                var maxW = PageW - Margin * 2;
                var maxH = 270f;
                var scale = Math.Min(maxW / bitmap.Width, maxH / bitmap.Height);
                var w = bitmap.Width * scale;
                var h = bitmap.Height * scale;
                canvas.DrawText("定位并校正后的印刷区域", Margin, y + 12, headingPaint); y += 22;
                canvas.DrawBitmap(bitmap, new SKRect(Margin, y, Margin + w, y + h));
                y += h + 20;
            }
        }
        document.EndPage();

        var rows = record.Comparisons.OrderBy(x => x.Index).ToList();
        var index = 0;
        while (index < rows.Count)
        {
            canvas = document.BeginPage(PageW, PageH);
            y = Margin;
            canvas.DrawText("逐行文字比对明细", Margin, y, titlePaint); y += 28;
            DrawTableHeader(canvas, headingPaint, linePaint, y); y += 28;

            while (index < rows.Count && y < PageH - 70)
            {
                var row = rows[index++];
                var statusColor = row.IsMatch ? new SKColor(21,128,61) : new SKColor(185,28,28);
                canvas.DrawText(row.Index.ToString("000"), Margin + 4, y + 15, textPaint);
                DrawClippedText(canvas, row.TemplateText, Margin + 42, y + 15, 178, textPaint);
                DrawClippedText(canvas, row.ActualText, Margin + 225, y + 15, 178, textPaint);
                canvas.DrawText(row.SimilarityText, Margin + 410, y + 15, textPaint);
                using var statusPaint = NewTextPaint(boldTypeface, 10, statusColor);
                canvas.DrawText(row.Status, Margin + 475, y + 15, statusPaint);
                y += 27;
                canvas.DrawLine(Margin, y, PageW - Margin, y, linePaint);
                if (!row.IsMatch)
                {
                    canvas.DrawText("差异：模板与实拍 OCR 内容不一致", Margin + 42, y + 13, mutedPaint);
                    y += 19;
                }
            }
            document.EndPage();
        }

        document.Close();
        return outputPath;
    }

    private static SKPaint NewTextPaint(SKTypeface typeface, float size, SKColor color)
        => new() { Typeface = typeface, TextSize = size, Color = color, IsAntialias = true };

    private static void DrawMeta(SKCanvas canvas, SKPaint paint, ref float y, string label, string value)
    {
        canvas.DrawText($"{label}：{value}", Margin, y, paint);
        y += 19;
    }

    private static void DrawTableHeader(SKCanvas canvas, SKPaint paint, SKPaint line, float y)
    {
        canvas.DrawText("序号", Margin + 4, y + 15, paint);
        canvas.DrawText("模板文字", Margin + 42, y + 15, paint);
        canvas.DrawText("实拍识别", Margin + 225, y + 15, paint);
        canvas.DrawText("相似度", Margin + 410, y + 15, paint);
        canvas.DrawText("结果", Margin + 475, y + 15, paint);
        canvas.DrawLine(Margin, y + 27, PageW - Margin, y + 27, line);
    }

    private static void DrawClippedText(SKCanvas canvas, string text, float x, float y, float maxWidth, SKPaint paint)
    {
        var value = text ?? string.Empty;
        while (value.Length > 1 && paint.MeasureText(value) > maxWidth) value = value[..^2] + "…";
        canvas.DrawText(value, x, y, paint);
    }

    private static string Sanitize(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "image" : value;
    }
}
