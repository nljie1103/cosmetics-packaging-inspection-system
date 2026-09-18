namespace PdfTemplateManager.Models;

public sealed record SelectionRegion(
    double X,
    double Y,
    double Width,
    double Height,
    double NormalizedX,
    double NormalizedY,
    double NormalizedWidth,
    double NormalizedHeight)
{
    public bool IsValid => Width > 0 && Height > 0 && NormalizedWidth > 0 && NormalizedHeight > 0;
}
