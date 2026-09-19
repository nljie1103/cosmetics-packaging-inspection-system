namespace PackagingPrintInspector.Models;

public sealed class LocalizationResult
{
    public bool Success { get; init; }
    public string Method { get; init; } = string.Empty;
    public double Confidence { get; init; }
    public int SourceWidth { get; init; }
    public int SourceHeight { get; init; }
    public int AlignedWidth { get; init; }
    public int AlignedHeight { get; init; }
    public List<double[]> SourceQuad { get; init; } = [];
    public byte[]? AlignedPngBytes { get; init; }
    public double[]? AlignedToSourceHomography { get; init; }
    public string Message { get; init; } = string.Empty;
}
