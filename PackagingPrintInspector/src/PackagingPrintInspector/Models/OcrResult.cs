namespace PackagingPrintInspector.Models;

public sealed class OcrResult
{
    public int ImageWidth { get; init; }
    public int ImageHeight { get; init; }
    public TimeSpan Elapsed { get; init; }
    public List<OcrLine> Lines { get; init; } = [];
}
