namespace PdfTemplateManager.Models;

public sealed class OcrResult
{
    public int ImageWidth { get; init; }
    public int ImageHeight { get; init; }
    public TimeSpan Elapsed { get; init; }
    public List<OcrLine> Lines { get; init; } = [];
    public List<OcrRegionResult> Regions { get; init; } = [];
    public List<LogicalField> LogicalFields { get; init; } = [];
}
