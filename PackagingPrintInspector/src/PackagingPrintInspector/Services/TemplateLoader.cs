using System.Text.Json;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

public sealed class TemplateLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public LoadedTemplate LoadFromJson(string jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath) || !File.Exists(jsonPath))
            throw new FileNotFoundException("模板 result.json 不存在。", jsonPath);

        var directory = Path.GetDirectoryName(Path.GetFullPath(jsonPath))!;
        var json = File.ReadAllText(jsonPath, Encoding.UTF8);
        var data = JsonSerializer.Deserialize<TemplateData>(json, JsonOptions)
                   ?? throw new InvalidDataException("模板 JSON 无法解析。");

        var visualRegion = data.Regions
            .OrderBy(x => x.Index)
            .FirstOrDefault(x => string.Equals(x.Role, "visual_template", StringComparison.OrdinalIgnoreCase));

        var visualLines = visualRegion?.Lines is { Count: > 0 }
            ? visualRegion.Lines
            : data.Lines;

        if (visualLines.Count == 0)
            throw new InvalidDataException("模板中没有可用于定位/比对的 OCR 行数据，请先使用模板管理软件完成 OCR 并保存模板。");


        var logicalFieldExpectations = new List<LogicalFieldExpectation>();
        var groupedLineIndexes = new HashSet<int>();
        var visualRegionIndex = visualRegion?.Index ?? 1;
        foreach (var field in data.LogicalFields.Where(x => x.RegionIndex == visualRegionIndex && !string.IsNullOrWhiteSpace(x.Text)))
        {
            var sourceLines = visualLines
                .Where(x => field.SourceLineIndexes.Contains(x.Index))
                .OrderBy(x => x.CenterY)
                .ThenBy(x => x.CenterX)
                .ToList();
            if (sourceLines.Count < 2) continue;
            foreach (var line in sourceLines) groupedLineIndexes.Add(line.Index);
            logicalFieldExpectations.Add(new LogicalFieldExpectation
            {
                Text = field.Text.Trim(),
                RegionIndex = field.RegionIndex,
                SourceLines = sourceLines
            });
        }
        var visualLinesForComparison = visualLines
            .Where(x => !groupedLineIndexes.Contains(x.Index))
            .ToList();

        var referenceLines = data.Regions
            .Where(x => string.Equals(x.Role, "reference_text", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Index)
            .SelectMany(x => x.Lines)
            .ToList();

        var expectations = new List<ReferenceExpectation>();
        var notes = new List<string>();
        foreach (var line in referenceLines)
        {
            var text = line.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)) continue;

            var colon = FindColon(text);
            if (colon > 0 && colon < text.Length - 1)
            {
                var key = text[..colon].Trim();
                var value = text[(colon + 1)..].Trim();
                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
                {
                    expectations.Add(new ReferenceExpectation
                    {
                        Key = key,
                        ExpectedValue = value,
                        SourceText = text,
                        RegionIndex = line.RegionIndex
                    });
                    continue;
                }
            }

            // A reference line without a key/value separator is useful context, but it should not
            // become an automatic hard NG condition (e.g. "BU01水光蓝/BP03水珍珠" is a note that
            // describes two product variants on the design sheet rather than a literal line that
            // must appear in one physical label).
            notes.Add(text);
        }

        var roi = ResolveVisualImage(directory, data, visualRegion);

        return new LoadedTemplate
        {
            Directory = directory,
            JsonPath = Path.GetFullPath(jsonPath),
            RoiImagePath = roi,
            Data = data,
            VisualLines = visualLines,
            VisualLinesForComparison = visualLinesForComparison,
            LogicalFieldExpectations = logicalFieldExpectations,
            ReferenceLines = referenceLines,
            ReferenceExpectations = expectations,
            ReferenceNotes = notes
        };
    }

    private static string ResolveVisualImage(string directory, TemplateData data, TemplateRegionData? visualRegion)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(data.Image)) candidates.Add(data.Image);
        if (visualRegion is not null && !string.IsNullOrWhiteSpace(visualRegion.Image)) candidates.Add(visualRegion.Image);
        candidates.Add("roi.png");

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var path = Path.Combine(directory, candidate.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException("模板视觉定位图不存在。需要 roi.png 或 regions 中 visual_template 对应的图像。", Path.Combine(directory, "roi.png"));
    }

    private static int FindColon(string text)
    {
        var a = text.IndexOf('：');
        var b = text.IndexOf(':');
        if (a < 0) return b;
        if (b < 0) return a;
        return Math.Min(a, b);
    }
}
