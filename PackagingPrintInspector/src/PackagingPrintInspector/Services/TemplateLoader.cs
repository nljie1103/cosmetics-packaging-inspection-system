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

        if (data.Lines.Count == 0)
            throw new InvalidDataException("模板中没有 OCR 行数据，请先使用模板管理软件完成 OCR 并保存模板。");

        var roi = Path.Combine(directory, string.IsNullOrWhiteSpace(data.Image) ? "roi.png" : data.Image.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(roi))
        {
            roi = Path.Combine(directory, "roi.png");
            if (!File.Exists(roi)) throw new FileNotFoundException("模板 ROI 图像 roi.png 不存在。", roi);
        }

        return new LoadedTemplate
        {
            Directory = directory,
            JsonPath = Path.GetFullPath(jsonPath),
            RoiImagePath = roi,
            Data = data
        };
    }
}
