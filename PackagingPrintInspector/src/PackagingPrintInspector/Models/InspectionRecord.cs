namespace PackagingPrintInspector.Models;

public sealed class InspectionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string TemplateDirectory { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string SourceImagePath { get; set; } = string.Empty;
    public string SourceImageName { get; set; } = string.Empty;
    public string Result { get; set; } = "NG";
    public string LocalizationMethod { get; set; } = string.Empty;
    public double LocalizationConfidence { get; set; }
    public double ElapsedSeconds { get; set; }
    public int TemplateLineCount { get; set; }
    public int MatchedLineCount { get; set; }
    public string PreviewImage { get; set; } = "source_preview.jpg";
    public string AnnotatedSourceImage { get; set; } = "source_annotated.jpg";
    public string AlignedImage { get; set; } = "aligned.png";
    public string AnnotatedAlignedImage { get; set; } = "aligned_annotated.png";
    public string ReportPdf { get; set; } = string.Empty;
    public int SourceWidth { get; set; }
    public int SourceHeight { get; set; }
    public List<double[]> LocalizationQuad { get; set; } = [];
    public List<LineComparison> Comparisons { get; set; } = [];

    public bool IsOk => string.Equals(Result, "OK", StringComparison.OrdinalIgnoreCase);
    public string TimestampText => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
    public string Summary => $"{MatchedLineCount}/{TemplateLineCount} 项通过";
}
