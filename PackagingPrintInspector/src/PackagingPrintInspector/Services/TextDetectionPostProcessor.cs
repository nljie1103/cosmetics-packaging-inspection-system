using Clipper2Lib;
using OpenCvSharp;

namespace PackagingPrintInspector.Services;

public sealed class TextDetectionPostProcessor
{
    public double Threshold { get; init; } = 0.20;
    public double BoxThreshold { get; init; } = 0.45;
    public double UnclipRatio { get; init; } = 1.40;
    public int MaxCandidates { get; init; } = 3000;
    public double MinSide { get; init; } = 3.0;

    public List<Point2f[]> Process(Mat probabilityMap, int originalWidth, int originalHeight)
    {
        if (probabilityMap.Empty()) return [];

        using var binaryFloat = new Mat();
        Cv2.Threshold(probabilityMap, binaryFloat, Threshold, 255, ThresholdTypes.Binary);
        using var binary = new Mat();
        binaryFloat.ConvertTo(binary, MatType.CV_8UC1);

        Cv2.FindContours(binary, out Point[][] contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);

        var boxes = new List<Point2f[]>();
        foreach (var contour in contours.Take(MaxCandidates))
        {
            if (contour.Length < 3) continue;
            var rect = Cv2.MinAreaRect(contour);
            if (Math.Min(rect.Size.Width, rect.Size.Height) < MinSide) continue;

            var score = BoxScoreFast(probabilityMap, rect.Points());
            if (score < BoxThreshold) continue;

            // PaddleOCR computes DB "unclip" from the minimum-area box rather than the raw
            // contour: distance = polygon_area * unclip_ratio / polygon_perimeter.
            // Keep that same geometry here before the round polygon offset.
            var miniBox = rect.Points();
            var path = new PathD(miniBox.Select(p => new PointD(p.X, p.Y)));
            var area = PolygonAreaAbs(path);
            var perimeter = PolygonPerimeter(path);
            if (area <= 0 || perimeter <= 0) continue;

            // Paddle uses pyclipper; Clipper2 performs the equivalent polygon offset in-process.
            var distance = area * UnclipRatio / perimeter;
            var expandedPaths = Clipper.InflatePaths(
                new PathsD { path },
                distance,
                JoinType.Round,
                EndType.Polygon,
                miterLimit: 2.0,
                precision: 3);

            if (expandedPaths.Count == 0) continue;
            var expandedContour = expandedPaths
                .OrderByDescending(PolygonAreaAbs)
                .First()
                .Select(p => new Point2f((float)p.x, (float)p.y))
                .ToArray();
            if (expandedContour.Length < 4) continue;

            var expandedRect = Cv2.MinAreaRect(expandedContour);
            var expandedPoints = OrderQuad(expandedRect.Points());
            if (ShortestSide(expandedPoints) < MinSide + 2) continue;

            var scaleX = originalWidth / (double)probabilityMap.Width;
            var scaleY = originalHeight / (double)probabilityMap.Height;
            var mapped = expandedPoints.Select(p => new Point2f(
                    (float)Math.Clamp(p.X * scaleX, 0, originalWidth - 1),
                    (float)Math.Clamp(p.Y * scaleY, 0, originalHeight - 1)))
                .ToArray();

            boxes.Add(OrderQuad(mapped));
        }

        return boxes;
    }

    private static double PolygonAreaAbs(PathD path)
    {
        if (path.Count < 3) return 0;
        double twiceArea = 0;
        for (var i = 0; i < path.Count; i++)
        {
            var a = path[i];
            var b = path[(i + 1) % path.Count];
            twiceArea += a.x * b.y - b.x * a.y;
        }
        return Math.Abs(twiceArea) * 0.5;
    }

    private static double PolygonPerimeter(PathD path)
    {
        if (path.Count < 2) return 0;
        double length = 0;
        for (var i = 0; i < path.Count; i++)
        {
            var a = path[i];
            var b = path[(i + 1) % path.Count];
            var dx = b.x - a.x;
            var dy = b.y - a.y;
            length += Math.Sqrt(dx * dx + dy * dy);
        }
        return length;
    }

    private static double BoxScoreFast(Mat probabilityMap, Point2f[] points)
    {
        var minX = Math.Max(0, (int)Math.Floor(points.Min(p => p.X)));
        var minY = Math.Max(0, (int)Math.Floor(points.Min(p => p.Y)));
        var maxX = Math.Min(probabilityMap.Width - 1, (int)Math.Ceiling(points.Max(p => p.X)));
        var maxY = Math.Min(probabilityMap.Height - 1, (int)Math.Ceiling(points.Max(p => p.Y)));
        if (maxX <= minX || maxY <= minY) return 0;

        var roiRect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        using var scoreRoi = new Mat(probabilityMap, roiRect);
        using var mask = Mat.Zeros(roiRect.Height, roiRect.Width, MatType.CV_8UC1).ToMat();

        var poly = points.Select(p => new Point(
            (int)Math.Round(p.X - minX),
            (int)Math.Round(p.Y - minY))).ToArray();
        Cv2.FillPoly(mask, [poly], Scalar.White);
        return Cv2.Mean(scoreRoi, mask).Val0;
    }

    public static Point2f[] OrderQuad(IReadOnlyList<Point2f> points)
    {
        if (points.Count != 4) throw new ArgumentException("A text box must have four points.", nameof(points));

        var tl = points.OrderBy(p => p.X + p.Y).First();
        var br = points.OrderByDescending(p => p.X + p.Y).First();
        var tr = points.OrderBy(p => p.Y - p.X).First();
        var bl = points.OrderByDescending(p => p.Y - p.X).First();
        return [tl, tr, br, bl];
    }

    private static double ShortestSide(IReadOnlyList<Point2f> p)
    {
        static double D(Point2f a, Point2f b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        return new[] { D(p[0], p[1]), D(p[1], p[2]), D(p[2], p[3]), D(p[3], p[0]) }.Min();
    }
}
