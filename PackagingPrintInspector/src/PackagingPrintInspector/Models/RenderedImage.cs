namespace PackagingPrintInspector.Models;

public sealed class RenderedImage
{
    public required byte[] PngBytes { get; init; }
    public required int PixelWidth { get; init; }
    public required int PixelHeight { get; init; }
}
