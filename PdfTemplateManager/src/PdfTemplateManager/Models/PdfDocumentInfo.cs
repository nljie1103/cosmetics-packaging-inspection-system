using System.Drawing;

namespace PdfTemplateManager.Models;

public sealed class PdfDocumentInfo
{
    public required string Path { get; init; }
    public required int PageCount { get; init; }
    public required IReadOnlyList<SizeF> PageSizes { get; init; }
}
