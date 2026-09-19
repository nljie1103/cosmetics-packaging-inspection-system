using System.Drawing;
using PdfTemplateManager.Models;

namespace PdfTemplateManager.Utils;

public static class CoordinateTransform
{
    public static RectangleF ToPdfBounds(SelectionRegion selection, SizeF pageSizePoints)
    {
        var x = Clamp(selection.NormalizedX, 0, 1) * pageSizePoints.Width;
        var y = Clamp(selection.NormalizedY, 0, 1) * pageSizePoints.Height;
        var width = Clamp(selection.NormalizedWidth, 0, 1 - selection.NormalizedX) * pageSizePoints.Width;
        var height = Clamp(selection.NormalizedHeight, 0, 1 - selection.NormalizedY) * pageSizePoints.Height;

        return new RectangleF((float)x, (float)y, (float)width, (float)height);
    }

    public static List<NormalizedPoint> RoiPolygonToPageNormalized(
        IEnumerable<double[]> roiPolygon,
        int roiWidth,
        int roiHeight,
        SelectionRegion selection)
    {
        if (roiWidth <= 0 || roiHeight <= 0)
            return [];

        return roiPolygon.Select(p =>
        {
            var roiX = p.Length > 0 ? p[0] / roiWidth : 0;
            var roiY = p.Length > 1 ? p[1] / roiHeight : 0;
            return new NormalizedPoint(
                Clamp(selection.NormalizedX + roiX * selection.NormalizedWidth, 0, 1),
                Clamp(selection.NormalizedY + roiY * selection.NormalizedHeight, 0, 1));
        }).ToList();
    }

    private static double Clamp(double value, double min, double max)
        => Math.Max(min, Math.Min(max, value));
}
