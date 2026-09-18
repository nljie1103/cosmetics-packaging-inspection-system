using System.Drawing;
using PDFtoImage;
using PdfTemplateManager.Models;
using SkiaSharp;

namespace PdfTemplateManager.Services;

public sealed class PdfRenderService
{
    public Task<PdfDocumentInfo> GetDocumentInfoAsync(string path, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var stream = File.OpenRead(path);
            var pageSizes = Conversion.GetPageSizes(stream).ToList();
            return new PdfDocumentInfo
            {
                Path = path,
                PageCount = pageSizes.Count,
                PageSizes = pageSizes
            };
        }, cancellationToken);

    public Task<RenderedImage> RenderPageAsync(
        string path,
        int pageIndex,
        int dpi = 144,
        CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var stream = File.OpenRead(path);
            using var bitmap = Conversion.ToImage(
                stream,
                pageIndex,
                leaveOpen: false,
                password: null,
                options: new RenderOptions(
                    Dpi: dpi,
                    WithAnnotations: true,
                    WithFormFill: true,
                    UseTiling: false));

            return Encode(bitmap);
        }, cancellationToken);

    public Task<RenderedImage> RenderRegionAsync(
        string path,
        int pageIndex,
        RectangleF boundsInPdfPoints,
        int dpi,
        CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (boundsInPdfPoints.Width <= 0 || boundsInPdfPoints.Height <= 0)
                throw new ArgumentOutOfRangeException(nameof(boundsInPdfPoints), "ROI must have a positive size.");

            using var stream = File.OpenRead(path);
            using var bitmap = Conversion.ToImage(
                stream,
                pageIndex,
                leaveOpen: false,
                password: null,
                options: new RenderOptions(
                    Dpi: dpi,
                    WithAnnotations: true,
                    WithFormFill: true,
                    Bounds: boundsInPdfPoints,
                    UseTiling: true,
                    DpiRelativeToBounds: true));

            return Encode(bitmap);
        }, cancellationToken);

    public static void SavePng(RenderedImage image, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllBytes(filePath, image.PngBytes);
    }

    private static RenderedImage Encode(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new RenderedImage
        {
            PngBytes = data.ToArray(),
            PixelWidth = bitmap.Width,
            PixelHeight = bitmap.Height
        };
    }
}
