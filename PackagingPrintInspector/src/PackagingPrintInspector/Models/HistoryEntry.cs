namespace PackagingPrintInspector.Models;

public sealed class HistoryEntry
{
    public required InspectionRecord Record { get; init; }
    public required string Directory { get; init; }
    public string TimestampText => Record.TimestampText;
    public string ImageName => Record.SourceImageName;
    public string TemplateName => Record.TemplateName;
    public string Result => Record.Result;
    public string Summary => Record.Summary;
}
