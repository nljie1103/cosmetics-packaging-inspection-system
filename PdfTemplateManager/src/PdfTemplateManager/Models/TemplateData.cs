namespace PdfTemplateManager.Models;

public sealed class TemplateData
{
    public string Version { get; set; } = "2.0";
    public string SourcePdf { get; set; } = string.Empty;
    public string SourcePdfPath { get; set; } = string.Empty;
    public int Page { get; set; }
    public int Dpi { get; set; }
    public PdfPageInfo PdfPage { get; set; } = new();

    // Backward-compatible primary visual-template payload used by v1.x consumers.
    public TemplateRegion Region { get; set; } = new();
    public string Image { get; set; } = "roi.png";
    public List<OcrLine> Lines { get; set; } = [];

    // v2.0 multi-region payload. Region 1 is always the localization/visual template.
    public List<TemplateRegionData> Regions { get; set; } = [];
    public List<OcrLine> AllLines { get; set; } = [];
    public List<LogicalField> LogicalFields { get; set; } = [];
}

public sealed class PdfPageInfo
{
    public double WidthPoints { get; set; }
    public double HeightPoints { get; set; }
    public string Unit { get; set; } = "PDF points (1/72 inch)";
}

public sealed class TemplateRegion
{
    public double XPoints { get; set; }
    public double YPoints { get; set; }
    public double WidthPoints { get; set; }
    public double HeightPoints { get; set; }
    public double NormalizedX { get; set; }
    public double NormalizedY { get; set; }
    public double NormalizedWidth { get; set; }
    public double NormalizedHeight { get; set; }
    public string CoordinateSystem { get; set; } = "PDF top-left coordinates; points + normalized page coordinates";
}
