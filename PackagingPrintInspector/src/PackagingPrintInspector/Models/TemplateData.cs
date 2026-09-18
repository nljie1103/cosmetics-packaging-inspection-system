namespace PackagingPrintInspector.Models;

public sealed class TemplateData
{
    public string Version { get; set; } = "1.0";
    public string SourcePdf { get; set; } = string.Empty;
    public string SourcePdfPath { get; set; } = string.Empty;
    public int Page { get; set; }
    public int Dpi { get; set; }
    public PdfPageInfo PdfPage { get; set; } = new();
    public TemplateRegion Region { get; set; } = new();
    public string Image { get; set; } = "roi.png";
    public List<OcrLine> Lines { get; set; } = [];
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
    public string CoordinateSystem { get; set; } = string.Empty;
}

public sealed class LoadedTemplate
{
    public required string Directory { get; init; }
    public required string JsonPath { get; init; }
    public required string RoiImagePath { get; init; }
    public required TemplateData Data { get; init; }
    public string DisplayName => Path.GetFileName(Directory.TrimEnd(Path.DirectorySeparatorChar));
}
