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

    public Task<string> SaveAsync(TemplateData data, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (data.Regions.Count == 0)
                throw new InvalidOperationException("模板没有可保存的 ROI 区域。");

            var baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(data.SourcePdf));
            var folderName = $"{baseName}_p{data.Page}_{DateTime.Now:yyyyMMdd_HHmmss}";
            var directory = Path.Combine(AppPaths.OutputDirectory, folderName);
            var linesDirectory = Path.Combine(directory, "lines");
            var regionsDirectory = Path.Combine(directory, "regions");
            Directory.CreateDirectory(linesDirectory);
            Directory.CreateDirectory(regionsDirectory);

            // Region 1 remains roi.png for backward compatibility with the inspection program.
            var primary = data.Regions.OrderBy(x => x.Index).First();
            if (primary.ImagePngBytes is null || primary.ImagePngBytes.Length == 0)
                throw new InvalidOperationException("区域 1 的高清图像不存在。请重新运行 OCR。 ");
            File.WriteAllBytes(Path.Combine(directory, "roi.png"), primary.ImagePngBytes);
            data.Image = "roi.png";

            foreach (var region in data.Regions.OrderBy(x => x.Index))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (region.ImagePngBytes is null || region.ImagePngBytes.Length == 0)
                    continue;

                var roleName = region.Role == TemplateRegionRoles.VisualTemplate ? "visual_template" : "reference_text";
                var fileName = $"region_{region.Index:000}_{roleName}.png";
                var relative = $"regions/{fileName}";
                File.WriteAllBytes(Path.Combine(regionsDirectory, fileName), region.ImagePngBytes);
                region.Image = relative;
            }

            // Use actual OCR text as the screenshot filename. Duplicate text is disambiguated.
            var allLines = data.AllLines.Count > 0
                ? data.AllLines.OrderBy(x => x.Index).ToList()
                : data.Regions.SelectMany(x => x.Lines).OrderBy(x => x.Index).ToList();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in allLines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (line.ImagePngBytes is null || line.ImagePngBytes.Length == 0)
                {
                    line.Image = string.Empty;
                    continue;
                }

                var fileName = BuildUniqueLineFileName(line, usedNames);
                line.Image = $"lines/{fileName}";
                File.WriteAllBytes(Path.Combine(linesDirectory, fileName), line.ImagePngBytes);
            }

            var json = JsonSerializer.Serialize(data, JsonOptions);
            File.WriteAllText(Path.Combine(directory, "result.json"), json, new UTF8Encoding(false));
            AppLogger.Info($"Multi-region template saved: {directory}; regions={data.Regions.Count}; lines={allLines.Count}; logicalFields={data.LogicalFields.Count}");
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
        var replacements = new Dictionary<char, char>
        {
            ['\\'] = '＼', ['/'] = '／', [':'] = '：', ['*'] = '＊', ['?'] = '？',
            ['\"'] = '＂', ['<'] = '＜', ['>'] = '＞', ['|'] = '｜'
        };

        var sb = new StringBuilder(value.Length);
        var previousWasSpace = false;
        foreach (var c in value.Trim())
        {
            if (char.IsControl(c)) continue;
            if (char.IsWhiteSpace(c))
            {
                if (!previousWasSpace) sb.Append(' ');
                previousWasSpace = true;
                continue;
            }
            previousWasSpace = false;
            sb.Append(replacements.TryGetValue(c, out var replacement) ? replacement : c);
        }

        var result = sb.ToString().Trim().TrimEnd('.', ' ');
        if (WindowsReservedNames.Contains(result)) result = $"_{result}";
        const int maxStemLength = 72;
        if (result.Length > maxStemLength) result = result[..maxStemLength].TrimEnd('.', ' ');
        return result;
    }

    private static string SanitizeFileName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "template" : value;
    }
}
