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
            File.WriteAllBytes(Path.Combine(dir, record.AlignedImage), localization.AlignedPngBytes);

        using (var source = Cv2.ImRead(record.SourceImagePath, ImreadModes.Grayscale))
        {
            if (!source.Empty())
            {
                var scale = Math.Min(1.0, 2400.0 / Math.Max(source.Width, source.Height));
                using var preview = new Mat();
                if (scale < 0.999) Cv2.Resize(source, preview, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area); else source.CopyTo(preview);
                Cv2.ImWrite(Path.Combine(dir, record.PreviewImage), preview, [new ImageEncodingParam(ImwriteFlags.JpegQuality, 88)]);
            }
        }

        File.WriteAllText(Path.Combine(dir, "record.json"), JsonSerializer.Serialize(record, JsonOptions), new UTF8Encoding(false));
        return dir;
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
