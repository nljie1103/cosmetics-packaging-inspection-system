using System.Text.Json.Serialization;

namespace PdfTemplateManager.Models;

public sealed class OcrLine
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
    // Human-verified standard text. When blank, consumers fall back to raw OCR Text.
    public string StandardText { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public List<double[]> Polygon { get; set; } = [];
    public string Image { get; set; } = string.Empty;
    public int RegionIndex { get; set; } = 1;
    public string RegionName { get; set; } = "标签主体";
    public string RegionRole { get; set; } = TemplateRegionRoles.VisualTemplate;
    public string LogicalFieldId { get; set; } = string.Empty;
    public string LogicalFieldText { get; set; } = string.Empty;

    [JsonIgnore]
    public byte[]? ImagePngBytes { get; set; }

    public string PolygonCoordinateSystem { get; set; } = "ROI pixels, origin at ROI top-left";

    public PixelBoundingBox BoundingBox
    {
        get
        {
            if (Polygon.Count == 0) return new PixelBoundingBox();
            var xs = Polygon.Where(p => p.Length > 0).Select(p => p[0]).ToArray();
            var ys = Polygon.Where(p => p.Length > 1).Select(p => p[1]).ToArray();
            if (xs.Length == 0 || ys.Length == 0) return new PixelBoundingBox();
            var minX = xs.Min();
            var maxX = xs.Max();
            var minY = ys.Min();
            var maxY = ys.Max();
            return new PixelBoundingBox
            {
                X = minX,
                Y = minY,
                Width = Math.Max(0, maxX - minX),
                Height = Math.Max(0, maxY - minY)
            };
        }
    }

    public List<NormalizedPoint> PageNormalizedPolygon { get; set; } = [];

    [JsonIgnore]
    public string EffectiveText => string.IsNullOrWhiteSpace(StandardText) ? Text : StandardText.Trim();

    [JsonIgnore]
    public bool IsTextCorrected => !string.IsNullOrWhiteSpace(StandardText) && !string.Equals(StandardText.Trim(), Text.Trim(), StringComparison.Ordinal);

    [JsonIgnore]
    public string RegionBadgeText => $"区域 {RegionIndex} · {(RegionRole == TemplateRegionRoles.VisualTemplate ? "定位模板" : "参考文字")}";

    [JsonIgnore]
    public string LogicalFieldBadgeText => string.IsNullOrWhiteSpace(LogicalFieldText) ? string.Empty : $"字段：{LogicalFieldText}";

    [JsonIgnore]
    public string BoundingBoxText
        => $"X {BoundingBox.X:F0} · Y {BoundingBox.Y:F0} · W {BoundingBox.Width:F0} · H {BoundingBox.Height:F0} px";

    [JsonIgnore]
    public double CenterY => Polygon.Count == 0 ? 0 : Polygon.Average(p => p[1]);

    [JsonIgnore]
    public double CenterX => Polygon.Count == 0 ? 0 : Polygon.Average(p => p[0]);
}

public sealed class PixelBoundingBox
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string Unit { get; set; } = "ROI pixels";
}
