namespace PackagingPrintInspector.Models;

public sealed class LineComparison
{
    public int Index { get; set; }
    public string TemplateText { get; set; } = string.Empty;
    public string ActualText { get; set; } = string.Empty;
    public double Similarity { get; set; }
    public double GeometryScore { get; set; }
    public double TemplateConfidence { get; set; }
    public double ActualConfidence { get; set; }
    public bool IsMatch { get; set; }
    public string ComparisonKind { get; set; } = "visual_text";
    public string Status => IsMatch ? "PASS" : "FAIL";
    public string SimilarityText => $"{Similarity:P1}";
    public List<double[]> ActualPolygonAligned { get; set; } = [];
    public List<NormalizedPoint> ActualPolygonOnSource { get; set; } = [];
}
