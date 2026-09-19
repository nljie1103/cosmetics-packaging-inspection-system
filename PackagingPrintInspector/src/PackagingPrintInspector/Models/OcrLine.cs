using System.Text.Json.Serialization;

namespace PackagingPrintInspector.Models;

public sealed class OcrLine
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
    public string StandardText { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public List<double[]> Polygon { get; set; } = [];
    public string Image { get; set; } = string.Empty;
    public int RegionIndex { get; set; } = 1;
    public string RegionName { get; set; } = string.Empty;
    public string RegionRole { get; set; } = string.Empty;
    public string LogicalFieldId { get; set; } = string.Empty;
    public string LogicalFieldText { get; set; } = string.Empty;

    [JsonIgnore]
    public byte[]? ImagePngBytes { get; set; }

    public string PolygonCoordinateSystem { get; set; } = "ROI pixels, origin at ROI top-left";
    public List<NormalizedPoint> PageNormalizedPolygon { get; set; } = [];

    [JsonIgnore]
    public string EffectiveText => string.IsNullOrWhiteSpace(StandardText) ? Text : StandardText.Trim();

    [JsonIgnore]
    public PixelBoundingBox BoundingBox
    {
        get
        {
            if (Polygon.Count == 0) return new PixelBoundingBox();
            var xs = Polygon.Where(p => p.Length > 0).Select(p => p[0]).ToArray();
            var ys = Polygon.Where(p => p.Length > 1).Select(p => p[1]).ToArray();
            if (xs.Length == 0 || ys.Length == 0) return new PixelBoundingBox();
            var minX = xs.Min(); var maxX = xs.Max(); var minY = ys.Min(); var maxY = ys.Max();
            return new PixelBoundingBox { X = minX, Y = minY, Width = maxX - minX, Height = maxY - minY };
        }
    }

    [JsonIgnore] public double CenterX => Polygon.Count == 0 ? 0 : Polygon.Average(p => p[0]);
    [JsonIgnore] public double CenterY => Polygon.Count == 0 ? 0 : Polygon.Average(p => p[1]);
}

public sealed class PixelBoundingBox
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string Unit { get; set; } = "ROI pixels";
}
