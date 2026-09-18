using OpenCvSharp;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

public sealed class LocalizationService
{
    public Task<LocalizationResult> LocateAsync(string templateImagePath, string sourceImagePath, CancellationToken cancellationToken = default)
        => Task.Run(() => Locate(templateImagePath, sourceImagePath, cancellationToken), cancellationToken);

    private LocalizationResult Locate(string templateImagePath, string sourceImagePath, CancellationToken token)
    {
        if (!File.Exists(templateImagePath)) throw new FileNotFoundException("模板 ROI 图不存在。", templateImagePath);
        if (!File.Exists(sourceImagePath)) throw new FileNotFoundException("实拍图像不存在。", sourceImagePath);

        AppLogger.Info($"Localization start. template='{templateImagePath}', source='{sourceImagePath}'");

        // Read only grayscale here. The teacher's 8192x12000 BMP is very large; reading a second
        // full-resolution BGR Mat would add roughly 300 MB and can make native OpenCV allocation
        // unstable. OCR does not need color, so the aligned grayscale ROI is sufficient.
        using var template = Cv2.ImRead(templateImagePath, ImreadModes.Grayscale);
        using var source = Cv2.ImRead(sourceImagePath, ImreadModes.Grayscale);
        if (template.Empty()) throw new InvalidDataException("无法读取模板 ROI 图像。请确认 roi.png 未损坏。 ");
        if (source.Empty()) throw new InvalidDataException("无法读取实拍图像。请确认图像格式和路径有效。 ");

        AppLogger.Info($"Localization images loaded. template={template.Width}x{template.Height}, source={source.Width}x{source.Height}");
        token.ThrowIfCancellationRequested();

        Candidate? contour = null;
        Candidate? feature = null;
        try
        {
            contour = TryLocateBrightLabel(template, source, token);
            if (contour is not null)
                AppLogger.Info($"Contour candidate: conf={contour.Value.Confidence:F3}");
        }
        catch (Exception ex)
        {
            AppLogger.Warning($"Contour localization skipped: {ex.Message}");
        }

        token.ThrowIfCancellationRequested();
        try
        {
            feature = TryLocateOrb(template, source, token);
            if (feature is not null)
                AppLogger.Info($"ORB candidate: conf={feature.Value.Confidence:F3}");
        }
        catch (Exception ex)
        {
            // Feature matching is a fallback. A failure here should not terminate the whole app.
            AppLogger.Warning($"ORB localization skipped: {ex.Message}");
        }

        var best = ChooseBest(contour, feature);
        if (best is null || !IsQuadSane(best.Value.Quad, source.Width, source.Height))
        {
            return new LocalizationResult
            {
                Success = false,
                SourceWidth = source.Width,
                SourceHeight = source.Height,
                Message = "未能稳定定位印刷模板。请确认标签完整位于黑底实拍图中，且模板 roi.png 与实拍标签为同一版式。"
            };
        }

        var ordered = OrderQuad(best.Value.Quad);
        if (!IsQuadSane(ordered, source.Width, source.Height))
            throw new InvalidOperationException("定位到的四边形不合法，已停止透视变换以避免程序异常退出。");

        // Cap the aligned image. PP-OCRv6 will resize internally; excessively large aligned
        // images only increase memory pressure without improving OCR significantly.
        const double maxTargetSide = 3000.0;
        var templateScale = Math.Min(1.0, maxTargetSide / Math.Max(template.Width, template.Height));
        var alignedW = Math.Clamp((int)Math.Round(template.Width * templateScale), 64, 4096);
        var alignedH = Math.Clamp((int)Math.Round(template.Height * templateScale), 64, 4096);

        var dst = new[]
        {
            new Point2f(0, 0),
            new Point2f(alignedW - 1, 0),
            new Point2f(alignedW - 1, alignedH - 1),
            new Point2f(0, alignedH - 1)
        };

        token.ThrowIfCancellationRequested();
        using var toAligned = Cv2.GetPerspectiveTransform(ordered, dst);
        if (toAligned.Empty()) throw new InvalidOperationException("无法计算模板透视变换矩阵。 ");

        using var aligned = new Mat();
        Cv2.WarpPerspective(source, aligned, toAligned, new OpenCvSharp.Size(alignedW, alignedH), InterpolationFlags.Cubic, BorderTypes.Replicate);
        if (aligned.Empty()) throw new InvalidOperationException("定位区域透视校正失败。 ");
        if (!Cv2.ImEncode(".png", aligned, out var alignedBytes) || alignedBytes.Length == 0)
            throw new InvalidOperationException("定位区域编码失败。 ");

        using var toSource = Cv2.GetPerspectiveTransform(dst, ordered);
        var inverse = new double[9];
        for (var r = 0; r < 3; r++)
            for (var c = 0; c < 3; c++)
                inverse[r * 3 + c] = toSource.At<double>(r, c);

        AppLogger.Info($"Localization success. method={best.Value.Method}, conf={best.Value.Confidence:F3}, aligned={alignedW}x{alignedH}");

        return new LocalizationResult
        {
            Success = true,
            Method = best.Value.Method,
            Confidence = Math.Clamp(best.Value.Confidence, 0, 1),
            SourceWidth = source.Width,
            SourceHeight = source.Height,
            AlignedWidth = alignedW,
            AlignedHeight = alignedH,
            SourceQuad = ordered.Select(p => new[] { (double)p.X, (double)p.Y }).ToList(),
            AlignedPngBytes = alignedBytes,
            AlignedToSourceHomography = inverse,
            Message = $"定位成功：{best.Value.Method}"
        };
    }

    private static Candidate? ChooseBest(Candidate? contour, Candidate? feature)
    {
        if (feature is { Confidence: >= 0.62 }) return feature;
        if (contour is { Confidence: >= 0.50 }) return contour;
        if (feature is not null && contour is not null)
            return feature.Value.Confidence >= contour.Value.Confidence ? feature : contour;
        return feature ?? contour;
    }

    private static Candidate? TryLocateBrightLabel(Mat template, Mat source, CancellationToken token)
    {
        var scale = Math.Min(1.0, 2400.0 / Math.Max(source.Width, source.Height));
        using var work = new Mat();
        if (scale < 0.999)
            Cv2.Resize(source, work, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area);
        else
            source.CopyTo(work);

        using var blur = new Mat();
        Cv2.GaussianBlur(work, blur, new OpenCvSharp.Size(5, 5), 0);
        using var binary = new Mat();
        Cv2.Threshold(blur, binary, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(9, 9));
        Cv2.MorphologyEx(binary, binary, MorphTypes.Close, kernel, iterations: 2);

        Cv2.FindContours(binary, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        var imageArea = work.Width * (double)work.Height;
        var expectedAspect = Math.Max(template.Width, template.Height) / (double)Math.Max(1, Math.Min(template.Width, template.Height));
        Candidate? best = null;

        foreach (var contour in contours)
        {
            token.ThrowIfCancellationRequested();
            var area = Cv2.ContourArea(contour);
            var areaRatio = area / Math.Max(1, imageArea);
            if (areaRatio < 0.0015 || areaRatio > 0.90) continue;

            var rect = Cv2.MinAreaRect(contour);
            var rw = Math.Max(1.0, rect.Size.Width);
            var rh = Math.Max(1.0, rect.Size.Height);
            var rectArea = rw * rh;
            var rectangularity = Math.Clamp(area / Math.Max(1.0, rectArea), 0, 1);
            var aspect = Math.Max(rw, rh) / Math.Max(1.0, Math.Min(rw, rh));
            var aspectScore = Math.Exp(-Math.Abs(Math.Log(Math.Max(0.01, aspect / expectedAspect))) * 1.7);
            var sizeScore = Math.Clamp(areaRatio / 0.05, 0, 1);
            var confidence = 0.50 * aspectScore + 0.35 * rectangularity + 0.15 * sizeScore;
            if (confidence < 0.32) continue;

            var points = rect.Points().Select(p => new Point2f((float)(p.X / scale), (float)(p.Y / scale))).ToArray();
            if (!IsQuadSane(points, source.Width, source.Height)) continue;
            var candidate = new Candidate("亮区轮廓定位", confidence, points);
            if (best is null || candidate.Confidence > best.Value.Confidence) best = candidate;
        }
        return best;
    }

    private static Candidate? TryLocateOrb(Mat template, Mat source, CancellationToken token)
    {
        var sourceScale = Math.Min(1.0, 2600.0 / Math.Max(source.Width, source.Height));
        var templateScale = Math.Min(1.0, 1400.0 / Math.Max(template.Width, template.Height));
        using var sourceSmall = new Mat();
        using var templateSmall = new Mat();
        if (sourceScale < 0.999)
            Cv2.Resize(source, sourceSmall, new OpenCvSharp.Size(), sourceScale, sourceScale, InterpolationFlags.Area);
        else source.CopyTo(sourceSmall);
        if (templateScale < 0.999)
            Cv2.Resize(template, templateSmall, new OpenCvSharp.Size(), templateScale, templateScale, InterpolationFlags.Area);
        else template.CopyTo(templateSmall);

        token.ThrowIfCancellationRequested();
        using var orb = ORB.Create(2800, 1.2f, 8, 31, 0, 2, ORBScoreType.Harris, 31, 12);
        using var descTemplate = new Mat();
        using var descSource = new Mat();
        orb.DetectAndCompute(templateSmall, null, out KeyPoint[] kpTemplate, descTemplate);
        orb.DetectAndCompute(sourceSmall, null, out KeyPoint[] kpSource, descSource);
        if (descTemplate.Empty() || descSource.Empty() || kpTemplate.Length < 10 || kpSource.Length < 10) return null;

        using var matcher = new BFMatcher(NormTypes.Hamming, crossCheck: false);
        var pairs = matcher.KnnMatch(descTemplate, descSource, k: 2);
        var good = new List<DMatch>();
        foreach (var pair in pairs)
            if (pair.Length >= 2 && pair[0].Distance < 0.75f * pair[1].Distance)
                good.Add(pair[0]);
        if (good.Count < 10) return null;

        var srcPts = good.Select(m => kpTemplate[m.QueryIdx].Pt).ToArray();
        var dstPts = good.Select(m => kpSource[m.TrainIdx].Pt).ToArray();
        using var inlierMask = new Mat();
        using var srcInput = InputArray.Create(srcPts);
        using var dstInput = InputArray.Create(dstPts);
        using var homography = Cv2.FindHomography(srcInput, dstInput, HomographyMethods.Ransac, 4.0, inlierMask);
        if (homography.Empty()) return null;

        var templateCorners = new[]
        {
            new Point2f(0, 0), new Point2f(templateSmall.Width - 1, 0),
            new Point2f(templateSmall.Width - 1, templateSmall.Height - 1), new Point2f(0, templateSmall.Height - 1)
        };
        var projected = Cv2.PerspectiveTransform(templateCorners, homography)
            .Select(p => new Point2f((float)(p.X / sourceScale), (float)(p.Y / sourceScale))).ToArray();

        if (!IsQuadSane(projected, source.Width, source.Height)) return null;

        var inliers = 0;
        if (!inlierMask.Empty())
        {
            var rows = inlierMask.Rows;
            for (var i = 0; i < rows; i++)
                if (inlierMask.At<byte>(i, 0) != 0) inliers++;
        }
        var inlierRatio = inliers / (double)Math.Max(1, good.Count);
        var countScore = Math.Clamp(good.Count / 40.0, 0, 1);
        var confidence = 0.74 * inlierRatio + 0.26 * countScore;
        return new Candidate("ORB 特征配准", confidence, projected);
    }

    private static bool IsQuadSane(IReadOnlyList<Point2f> quad, int width, int height)
    {
        if (quad.Count != 4 || width <= 0 || height <= 0) return false;
        foreach (var p in quad)
        {
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return false;
            // Allow some RANSAC overshoot, but reject wildly projected quads.
            if (p.X < -width * 0.25 || p.X > width * 1.25 || p.Y < -height * 0.25 || p.Y > height * 1.25) return false;
        }

        var ordered = OrderQuad(quad);
        var area = Math.Abs(PolygonArea(ordered));
        var ratio = area / Math.Max(1.0, width * (double)height);
        if (ratio < 0.0005 || ratio > 0.95) return false;

        static double D(Point2f a, Point2f b)
        {
            var dx = a.X - b.X; var dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
        var minSide = Math.Min(Math.Min(D(ordered[0], ordered[1]), D(ordered[1], ordered[2])), Math.Min(D(ordered[2], ordered[3]), D(ordered[3], ordered[0])));
        return minSide >= 20;
    }

    public static List<NormalizedPoint> MapAlignedPolygonToSource(IEnumerable<double[]> polygon, LocalizationResult localization)
    {
        if (localization.AlignedToSourceHomography is not { Length: 9 } h || localization.SourceWidth <= 0 || localization.SourceHeight <= 0)
            return [];

        var result = new List<NormalizedPoint>();
        foreach (var point in polygon)
        {
            if (point.Length < 2) continue;
            var x = point[0]; var y = point[1];
            var w = h[6] * x + h[7] * y + h[8];
            if (Math.Abs(w) < 1e-9) continue;
            var sx = (h[0] * x + h[1] * y + h[2]) / w;
            var sy = (h[3] * x + h[4] * y + h[5]) / w;
            result.Add(new NormalizedPoint
            {
                X = Math.Clamp(sx / localization.SourceWidth, 0, 1),
                Y = Math.Clamp(sy / localization.SourceHeight, 0, 1)
            });
        }
        return result;
    }

    private static Point2f[] OrderQuad(IReadOnlyList<Point2f> points)
    {
        var tl = points.OrderBy(p => p.X + p.Y).First();
        var br = points.OrderByDescending(p => p.X + p.Y).First();
        var tr = points.OrderBy(p => p.Y - p.X).First();
        var bl = points.OrderByDescending(p => p.Y - p.X).First();
        return [tl, tr, br, bl];
    }

    private static double PolygonArea(IReadOnlyList<Point2f> p)
    {
        double a = 0;
        for (var i = 0; i < p.Count; i++)
        {
            var q = p[(i + 1) % p.Count];
            a += p[i].X * q.Y - q.X * p[i].Y;
        }
        return a * 0.5;
    }

    private readonly record struct Candidate(string Method, double Confidence, Point2f[] Quad);
}
