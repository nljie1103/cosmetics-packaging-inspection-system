using System.Text.Encodings.Web;
using System.Text.Json;
using OpenCvSharp;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector.Services;

public sealed class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public Task<string> SaveAsync(InspectionRecord record, LocalizationResult localization, CancellationToken token = default)
        => Task.Run(() => Save(record, localization, token), token);

    private string Save(InspectionRecord record, LocalizationResult localization, CancellationToken token)
    {
        var folderName = $"{record.Timestamp:yyyyMMdd_HHmmss}_{Sanitize(Path.GetFileNameWithoutExtension(record.SourceImageName))}_{record.Result}_{record.Id[..6]}";
        var dir = Path.Combine(AppPaths.HistoryDirectory, folderName);
        Directory.CreateDirectory(dir);
        token.ThrowIfCancellationRequested();

        if (localization.AlignedPngBytes is { Length: > 0 })
        {
            File.WriteAllBytes(Path.Combine(dir, record.AlignedImage), localization.AlignedPngBytes);
            SaveAnnotatedAligned(record, localization, Path.Combine(dir, record.AnnotatedAlignedImage));
        }

        SaveSourcePreviews(record, localization, dir);

        File.WriteAllText(Path.Combine(dir, "record.json"), JsonSerializer.Serialize(record, JsonOptions), new UTF8Encoding(false));
        return dir;
    }

    private static void SaveSourcePreviews(InspectionRecord record, LocalizationResult localization, string dir)
    {
        using var sourceGray = Cv2.ImRead(record.SourceImagePath, ImreadModes.Grayscale);
        if (sourceGray.Empty()) return;

        var scale = Math.Min(1.0, 2400.0 / Math.Max(sourceGray.Width, sourceGray.Height));
        using var previewGray = new Mat();
        if (scale < 0.999)
            Cv2.Resize(sourceGray, previewGray, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area);
        else
            sourceGray.CopyTo(previewGray);

        Cv2.ImWrite(Path.Combine(dir, record.PreviewImage), previewGray,
            [new ImageEncodingParam(ImwriteFlags.JpegQuality, 88)]);

        using var annotated = new Mat();
        Cv2.CvtColor(previewGray, annotated, ColorConversionCodes.GRAY2BGR);
        var lineWidth = Math.Max(2, (int)Math.Round(Math.Max(annotated.Width, annotated.Height) / 900.0));

        // Localization polygon: blue/cyan. Coordinates are source-image pixels and must be scaled.
        if (localization.SourceQuad.Count >= 4)
        {
            var quad = localization.SourceQuad
                .Where(p => p.Length >= 2)
                .Select(p => new OpenCvSharp.Point(
                    (int)Math.Round(p[0] * scale),
                    (int)Math.Round(p[1] * scale)))
                .ToArray();
            if (quad.Length >= 4)
                Cv2.Polylines(annotated, [quad], true, new Scalar(255, 160, 0), lineWidth + 1, LineTypes.AntiAlias);
        }

        // Failed OCR polygons: red. These were mapped back to normalized source coordinates.
        foreach (var comparison in record.Comparisons.Where(x => !x.IsMatch))
        {
            var polygon = comparison.ActualPolygonOnSource
                .Select(p => new OpenCvSharp.Point(
                    (int)Math.Round(p.X * annotated.Width),
                    (int)Math.Round(p.Y * annotated.Height)))
                .ToArray();
            if (polygon.Length >= 2)
                Cv2.Polylines(annotated, [polygon], true, new Scalar(0, 0, 255), lineWidth + 1, LineTypes.AntiAlias);
        }

        Cv2.ImWrite(Path.Combine(dir, record.AnnotatedSourceImage), annotated,
            [new ImageEncodingParam(ImwriteFlags.JpegQuality, 92)]);
    }

    private static void SaveAnnotatedAligned(InspectionRecord record, LocalizationResult localization, string outputPath)
    {
        if (localization.AlignedPngBytes is not { Length: > 0 }) return;
        using var raw = Cv2.ImDecode(localization.AlignedPngBytes, ImreadModes.Color);
        if (raw.Empty()) return;

        var lineWidth = Math.Max(2, (int)Math.Round(Math.Max(raw.Width, raw.Height) / 700.0));
        // Blue border means this entire image is the localized/rectified print region.
        Cv2.Rectangle(raw, new Rect(1, 1, Math.Max(1, raw.Width - 2), Math.Max(1, raw.Height - 2)),
            new Scalar(255, 160, 0), lineWidth, LineTypes.AntiAlias);

        foreach (var comparison in record.Comparisons.Where(x => !x.IsMatch))
        {
            var polygon = comparison.ActualPolygonAligned
                .Where(p => p.Length >= 2)
                .Select(p => new OpenCvSharp.Point((int)Math.Round(p[0]), (int)Math.Round(p[1])))
                .ToArray();
            if (polygon.Length >= 2)
                Cv2.Polylines(raw, [polygon], true, new Scalar(0, 0, 255), lineWidth + 1, LineTypes.AntiAlias);
        }

        Cv2.ImWrite(outputPath, raw);
    }

    public void UpdateRecord(InspectionRecord record, string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "record.json"), JsonSerializer.Serialize(record, JsonOptions), new UTF8Encoding(false));
    }

    public IReadOnlyList<(InspectionRecord Record, string Directory)> LoadAll()
    {
        var list = new List<(InspectionRecord, string)>();
        if (!Directory.Exists(AppPaths.HistoryDirectory)) return list;
        foreach (var file in Directory.EnumerateFiles(AppPaths.HistoryDirectory, "record.json", SearchOption.AllDirectories))
        {
            try
            {
                var record = JsonSerializer.Deserialize<InspectionRecord>(File.ReadAllText(file, Encoding.UTF8), JsonOptions);
                if (record is not null) list.Add((record, Path.GetDirectoryName(file)!));
            }
            catch (Exception ex)
            {
                AppLogger.Warning($"历史记录读取失败 '{file}': {ex.Message}");
            }
        }
        return list.OrderByDescending(x => x.Item1.Timestamp).ToList();
    }

    private static string Sanitize(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "image" : value;
    }
}
