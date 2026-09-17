using System.Text.Encodings.Web;
using System.Text.Json;
using PdfTemplateManager.Models;
using PdfTemplateManager.Utils;

namespace PdfTemplateManager.Services;

public sealed class TemplateSaveService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public Task<string> SaveAsync(TemplateData data, RenderedImage roiImage, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(data.SourcePdf));
            var folderName = $"{baseName}_p{data.Page}_{DateTime.Now:yyyyMMdd_HHmmss}";
            var directory = Path.Combine(AppPaths.OutputDirectory, folderName);
            var linesDirectory = Path.Combine(directory, "lines");
            Directory.CreateDirectory(linesDirectory);

            File.WriteAllBytes(Path.Combine(directory, "roi.png"), roiImage.PngBytes);
            foreach (var line in data.Lines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (line.ImagePngBytes is null || line.ImagePngBytes.Length == 0) continue;
                var relative = string.IsNullOrWhiteSpace(line.Image) ? $"lines/line_{line.Index:000}.png" : line.Image;
                var target = Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, line.ImagePngBytes);
            }

            var json = JsonSerializer.Serialize(data, JsonOptions);
            File.WriteAllText(Path.Combine(directory, "result.json"), json, new System.Text.UTF8Encoding(false));
            AppLogger.Info($"Template saved: {directory}");
            return directory;
        }, cancellationToken);

    private static string SanitizeFileName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "template" : value;
    }
}
