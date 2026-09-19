namespace PackagingPrintInspector.Models;

public sealed class TemplateData
{
    public string Version { get; set; } = "1.0";
    public string SourcePdf { get; set; } = string.Empty;
    public string SourcePdfPath { get; set; } = string.Empty;
    public int Page { get; set; }
    public int Dpi { get; set; }
    public PdfPageInfo PdfPage { get; set; } = new();

    // v1.x / v2.x compatibility payload. In v2 this is intentionally only the primary visual region.
    public TemplateRegion Region { get; set; } = new();
    public string Image { get; set; } = "roi.png";
    public List<OcrLine> Lines { get; set; } = [];

    // v2.0 multi-region template payload produced by PDF Template Manager v0.3.0+.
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
    public string CoordinateSystem { get; set; } = string.Empty;
}

public sealed class TemplateRegionData
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public TemplateRegion Region { get; set; } = new();
    public string Image { get; set; } = string.Empty;
    public List<OcrLine> Lines { get; set; } = [];
}

public sealed class LogicalField
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public int RegionIndex { get; set; } = 1;
    public List<int> SourceLineIndexes { get; set; } = [];
    public List<string> SourceTexts { get; set; } = [];
    public string Source { get; set; } = string.Empty;
}

public sealed class ReferenceExpectation
{
    public string Key { get; set; } = string.Empty;
    public string ExpectedValue { get; set; } = string.Empty;
    public string SourceText { get; set; } = string.Empty;
    public int RegionIndex { get; set; }
}

public sealed class LogicalFieldExpectation
{
    public string Text { get; set; } = string.Empty;
    public int RegionIndex { get; set; }
    public List<OcrLine> SourceLines { get; set; } = [];
}

public sealed class LoadedTemplate
{
    public required string Directory { get; init; }
    public required string JsonPath { get; init; }
    public required string RoiImagePath { get; init; }
    public required TemplateData Data { get; init; }
    public required List<OcrLine> VisualLines { get; init; }
    public required List<OcrLine> VisualLinesForComparison { get; init; }
    public required List<LogicalFieldExpectation> LogicalFieldExpectations { get; init; }
    public required List<OcrLine> ReferenceLines { get; init; }
    public required List<ReferenceExpectation> ReferenceExpectations { get; init; }
    public required List<string> ReferenceNotes { get; init; }

    public string DisplayName => Path.GetFileName(Directory.TrimEnd(Path.DirectorySeparatorChar));
    public bool IsMultiRegion => Data.Regions.Count > 1;
    public int RequiredComparisonCount => VisualLinesForComparison.Count + LogicalFieldExpectations.Count + ReferenceExpectations.Count;
}
