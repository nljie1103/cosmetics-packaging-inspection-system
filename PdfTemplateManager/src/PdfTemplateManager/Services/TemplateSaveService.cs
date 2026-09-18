using System.Text;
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

    private static readonly HashSet<string> WindowsReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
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

            // Use the actual OCR text as the line-image filename so saved templates are easy to inspect.
            // Duplicated OCR text is disambiguated as "text (2).png", "text (3).png", etc.
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in data.Lines.OrderBy(x => x.Index))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (line.ImagePngBytes is null || line.ImagePngBytes.Length == 0)
                {
                    line.Image = string.Empty;
                    continue;
                }

                var fileName = BuildUniqueLineFileName(line, usedNames);
                line.Image = $"lines/{fileName}";
                var target = Path.Combine(linesDirectory, fileName);
                File.WriteAllBytes(target, line.ImagePngBytes);
            }

            var json = JsonSerializer.Serialize(data, JsonOptions);
            File.WriteAllText(Path.Combine(directory, "result.json"), json, new UTF8Encoding(false));
            AppLogger.Info($"Template saved: {directory}");
            return directory;
        }, cancellationToken);

    private static string BuildUniqueLineFileName(OcrLine line, HashSet<string> usedNames)
    {
        var stem = SanitizeOcrTextForFileName(line.Text);
        if (string.IsNullOrWhiteSpace(stem))
            stem = $"第{Math.Max(1, line.Index):000}行";

        var candidate = $"{stem}.png";
        var suffix = 2;
        while (!usedNames.Add(candidate))
        {
            candidate = $"{stem} ({suffix}).png";
            suffix++;
        }

        return candidate;
    }

    private static string SanitizeOcrTextForFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        // Keep the filename visually close to the OCR result. Characters forbidden by Windows
        // are replaced with their full-width Unicode counterparts instead of opaque underscores.
        var replacements = new Dictionary<char, char>
        {
            ['\\'] = '＼',
            ['/'] = '／',
            [':'] = '：',
            ['*'] = '＊',
            ['?'] = '？',
            ['\"'] = '＂',
            ['<'] = '＜',
            ['>'] = '＞',
            ['|'] = '｜'
        };

        var sb = new StringBuilder(value.Length);
        var previousWasSpace = false;
        foreach (var c in value.Trim())
        {
            if (char.IsControl(c))
                continue;

            if (char.IsWhiteSpace(c))
            {
                if (!previousWasSpace)
                {
                    sb.Append(' ');
                    previousWasSpace = true;
                }
                continue;
            }

            previousWasSpace = false;
            sb.Append(replacements.TryGetValue(c, out var replacement) ? replacement : c);
        }

        var result = sb.ToString().Trim().TrimEnd('.', ' ');
        if (WindowsReservedNames.Contains(result))
            result = $"_{result}";

        // Long OCR sentences can exceed Windows path limits once the template folder is included.
        // Preserve the readable leading text while keeping the final path practical.
        const int maxStemLength = 80;
        if (result.Length > maxStemLength)
            result = result[..maxStemLength].TrimEnd('.', ' ');

        return result;
    }

    private static string SanitizeFileName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "template" : value;
    }
}
