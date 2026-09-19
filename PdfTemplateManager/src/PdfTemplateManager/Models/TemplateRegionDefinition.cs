using System.Text.Json.Serialization;

namespace PdfTemplateManager.Models;

public static class TemplateRegionRoles
{
    public const string VisualTemplate = "visual_template";
    public const string ReferenceText = "reference_text";
}

public sealed class OcrRegionResult
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = TemplateRegionRoles.ReferenceText;
    public SelectionRegion Selection { get; set; } = new(0, 0, 0, 0, 0, 0, 0, 0);
    public List<OcrLine> Lines { get; set; } = [];

    [JsonIgnore]
    public RenderedImage? RenderedImage { get; set; }
}

public sealed class TemplateRegionData
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = TemplateRegionRoles.ReferenceText;
    public TemplateRegion Region { get; set; } = new();
    public string Image { get; set; } = string.Empty;
    public List<OcrLine> Lines { get; set; } = [];

    [JsonIgnore]
    public byte[]? ImagePngBytes { get; set; }
}

public sealed class LogicalField
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public int RegionIndex { get; set; } = 1;
    public List<int> SourceLineIndexes { get; set; } = [];
    public List<string> SourceTexts { get; set; } = [];
    public string Source { get; set; } = "manual_merge";
}
