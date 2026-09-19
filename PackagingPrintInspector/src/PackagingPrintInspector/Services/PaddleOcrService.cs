using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

public sealed class PaddleOcrService : IDisposable
{
    private readonly ModelBundle _bundle;
    private readonly InferenceSession _detSession;
    private readonly InferenceSession _recSession;
    private readonly string _detInputName;
    private readonly string _recInputName;
    private readonly IReadOnlyList<string> _dictionary;
    private readonly OcrRuntimeConfig _runtimeConfig;
    private readonly TextDetectionPostProcessor _detPostProcessor;
    private readonly TextRecognitionDecoder _recDecoder = new();
    private bool _disposed;

    public PaddleOcrService(ModelBundle bundle)
    {
        _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
        if (!bundle.IsComplete)
            throw new InvalidOperationException("OCR model bundle is incomplete.");

        var options = new SessionOptions
        {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            InterOpNumThreads = Math.Max(1, Environment.ProcessorCount / 2),
            IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount - 1)
        };

        _detSession = new InferenceSession(bundle.DetectionModelPath, options);
        _recSession = new InferenceSession(bundle.RecognitionModelPath, options);
        _detInputName = _detSession.InputMetadata.Keys.First();
        _recInputName = _recSession.InputMetadata.Keys.First();
        _dictionary = LoadDictionary(bundle);
        _runtimeConfig = OcrRuntimeConfig.Load(bundle);
        _detPostProcessor = new TextDetectionPostProcessor
        {
            Threshold = _runtimeConfig.DetThreshold,
            BoxThreshold = _runtimeConfig.DetBoxThreshold,
            UnclipRatio = _runtimeConfig.DetUnclipRatio,
            MaxCandidates = _runtimeConfig.DetMaxCandidates
        };

        AppLogger.Info($"PP-OCRv6 initialized. Det='{bundle.DetectionModelPath}', Rec='{bundle.RecognitionModelPath}', chars={_dictionary.Count}");
    }

    public string GetMetadataSummary()
    {
        static string Describe(IReadOnlyDictionary<string, NodeMetadata> metadata)
            => string.Join("; ", metadata.Select(pair =>
                $"{pair.Key}:{pair.Value.ElementType.Name}[{string.Join(',', pair.Value.Dimensions)}]"));

        return string.Join(Environment.NewLine,
        [
            $"Det model: {_bundle.DetectionModelPath}",
            $"Det inputs: {Describe(_detSession.InputMetadata)}",
            $"Det outputs: {Describe(_detSession.OutputMetadata)}",
            $"Rec model: {_bundle.RecognitionModelPath}",
            $"Rec inputs: {Describe(_recSession.InputMetadata)}",
            $"Rec outputs: {Describe(_recSession.OutputMetadata)}",
            $"Dictionary chars: {_dictionary.Count}",
            $"Runtime config: det_thresh={_runtimeConfig.DetThreshold:F3}, box_thresh={_runtimeConfig.DetBoxThreshold:F3}, unclip={_runtimeConfig.DetUnclipRatio:F2}, det_limit={_runtimeConfig.DetLimitSideLength}, rec={_runtimeConfig.RecNominalHeight}x{_runtimeConfig.RecNominalWidth}, rec_max_width={_runtimeConfig.RecMaxWidth}"
        ]);
    }

    public Task<OcrResult> RecognizeAsync(RenderedImage roiImage, CancellationToken cancellationToken = default)
        => Task.Run(() => Recognize(roiImage, cancellationToken), cancellationToken);

    public Task<List<OcrLine>> RecognizeGuidedAsync(
        RenderedImage alignedImage,
        IReadOnlyList<OcrLine> templateLines,
        int templateWidth,
        int templateHeight,
        CancellationToken cancellationToken = default)
        => Task.Run(() => RecognizeGuided(alignedImage, templateLines, templateWidth, templateHeight, cancellationToken), cancellationToken);

    private List<OcrLine> RecognizeGuided(
        RenderedImage alignedImage,
        IReadOnlyList<OcrLine> templateLines,
        int templateWidth,
        int templateHeight,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (templateWidth <= 0 || templateHeight <= 0 || templateLines.Count == 0) return [];

        using var source = Cv2.ImDecode(alignedImage.PngBytes, ImreadModes.Color);
        if (source.Empty()) throw new InvalidOperationException("Unable to decode the aligned image for template-guided OCR.");

        var result = new List<OcrLine>();
        foreach (var template in templateLines.OrderBy(x => x.Index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (template.Polygon.Count < 4) continue;

            var scaled = template.Polygon
                .Take(4)
                .Where(p => p.Length >= 2)
                .Select(p => new Point2f(
                    (float)(p[0] / templateWidth * source.Width),
                    (float)(p[1] / templateHeight * source.Height)))
                .ToArray();
            if (scaled.Length < 4) continue;

            using var crop = CropPerspective(source, scaled, horizontalPadRatio: 0.10, verticalPadRatio: 0.06);
            if (crop.Empty() || crop.Width < 2 || crop.Height < 2) continue;

            var (text, confidence) = RecognizeCrop(crop);
            if (string.IsNullOrWhiteSpace(text)) continue;

            Cv2.ImEncode(".png", crop, out var pngBytes);
            result.Add(new OcrLine
            {
                Index = template.Index,
                Text = text,
                StandardText = text,
                Confidence = confidence,
                Polygon = scaled.Select(p => new[] { (double)p.X, (double)p.Y }).ToList(),
                ImagePngBytes = pngBytes,
                RegionIndex = template.RegionIndex,
                RegionName = template.RegionName,
                RegionRole = template.RegionRole,
                LogicalFieldId = template.LogicalFieldId,
                LogicalFieldText = template.LogicalFieldText
            });
        }

        return result;
    }

    private OcrResult Recognize(RenderedImage roiImage, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var sw = Stopwatch.StartNew();

        using var source = Cv2.ImDecode(roiImage.PngBytes, ImreadModes.Color);
        if (source.Empty()) throw new InvalidOperationException("Unable to decode the rendered ROI image.");

        cancellationToken.ThrowIfCancellationRequested();
        var boxes = DetectTextBoxes(source, cancellationToken);
        var lines = new List<OcrLine>();

        foreach (var box in boxes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var crop = CropPerspective(source, box);
            if (crop.Empty() || crop.Width < 2 || crop.Height < 2) continue;

            var (text, confidence) = RecognizeCrop(crop);
            if (string.IsNullOrWhiteSpace(text)) continue;

            Cv2.ImEncode(".png", crop, out var pngBytes);
            lines.Add(new OcrLine
            {
                Text = text,
                StandardText = text,
                Confidence = confidence,
                Polygon = box.Select(p => new[] { (double)p.X, (double)p.Y }).ToList(),
                ImagePngBytes = pngBytes
            });
        }

        lines = SortReadingOrder(lines);
        for (var i = 0; i < lines.Count; i++)
        {
            lines[i].Index = i + 1;
            // The final image path is assigned by TemplateSaveService from the OCR text.
            lines[i].Image = string.Empty;
        }

        sw.Stop();
        return new OcrResult
        {
            ImageWidth = source.Width,
            ImageHeight = source.Height,
            Elapsed = sw.Elapsed,
            Lines = lines
        };
    }

    private List<Point2f[]> DetectTextBoxes(Mat source, CancellationToken cancellationToken)
    {
        var limitSide = Math.Max(32, _runtimeConfig.DetLimitSideLength);
        var srcH = source.Height;
        var srcW = source.Width;
        var ratio = Math.Min(1.0, limitSide / (double)Math.Max(srcH, srcW));
        var resizeH = Math.Max(32, (int)Math.Round(srcH * ratio / 32.0) * 32);
        var resizeW = Math.Max(32, (int)Math.Round(srcW * ratio / 32.0) * 32);

        // Respect fixed model dimensions when an exported ONNX uses them.
        var inputDims = _detSession.InputMetadata[_detInputName].Dimensions;
        if (inputDims.Length >= 4)
        {
            if (inputDims[2] > 0) resizeH = inputDims[2];
            if (inputDims[3] > 0) resizeW = inputDims[3];
        }

        using var resized = new Mat();
        Cv2.Resize(source, resized, new Size(resizeW, resizeH), 0, 0, InterpolationFlags.Linear);

        var hw = resizeH * resizeW;
        var inputData = new float[3 * hw];
        Parallel.For(0, resizeH, new ParallelOptions { CancellationToken = cancellationToken }, y =>
        {
            for (var x = 0; x < resizeW; x++)
            {
                var pixel = resized.At<Vec3b>(y, x); // BGR, matching PaddleOCR DecodeImage(img_mode=BGR)
                var offset = y * resizeW + x;
                inputData[offset] = (pixel.Item0 * _runtimeConfig.DetScale - _runtimeConfig.DetMean[0]) / _runtimeConfig.DetStd[0];
                inputData[hw + offset] = (pixel.Item1 * _runtimeConfig.DetScale - _runtimeConfig.DetMean[1]) / _runtimeConfig.DetStd[1];
                inputData[2 * hw + offset] = (pixel.Item2 * _runtimeConfig.DetScale - _runtimeConfig.DetMean[2]) / _runtimeConfig.DetStd[2];
            }
        });

        var inputTensor = new DenseTensor<float>(inputData, [1, 3, resizeH, resizeW]);
        using var results = _detSession.Run([NamedOnnxValue.CreateFromTensor(_detInputName, inputTensor)]);
        var candidate = results
            .Select(r => (result: r, tensor: TryAsFloatTensor(r)))
            .Where(x => x.tensor is not null && x.tensor.Dimensions.Length is 3 or 4)
            .OrderByDescending(x => x.tensor!.Dimensions[^1] * x.tensor.Dimensions[^2])
            .FirstOrDefault();

        if (candidate.tensor is null)
            throw new InvalidOperationException("No usable float probability map was found in the detection model outputs.");

        using var probabilityMap = TensorToProbabilityMap(candidate.tensor);
        return _detPostProcessor.Process(probabilityMap, srcW, srcH);
    }

    private (string Text, double Confidence) RecognizeCrop(Mat crop)
    {
        var recDims = _recSession.InputMetadata[_recInputName].Dimensions;
        var imgH = recDims.Length >= 3 && recDims[2] > 0 ? recDims[2] : _runtimeConfig.RecNominalHeight;
        var ratio = crop.Width / (double)Math.Max(crop.Height, 1);

        int inputWidth;
        if (recDims.Length >= 4 && recDims[3] > 0)
        {
            inputWidth = recDims[3];
        }
        else
        {
            // PaddleOCR's regular recognition path keeps 320 as the baseline width and
            // expands for unusually long lines. PP-OCRv6 HPI configs allow up to 3200.
            inputWidth = Math.Max(_runtimeConfig.RecNominalWidth, (int)Math.Ceiling(imgH * ratio));
            inputWidth = (int)Math.Ceiling(inputWidth / 8.0) * 8;
            inputWidth = Math.Clamp(inputWidth, 32, Math.Max(32, _runtimeConfig.RecMaxWidth));
        }

        var resizedWidth = Math.Min(inputWidth, Math.Max(1, (int)Math.Ceiling(imgH * ratio)));
        using var resized = new Mat();
        Cv2.Resize(crop, resized, new Size(resizedWidth, imgH), 0, 0, InterpolationFlags.Linear);

        var hw = imgH * inputWidth;
        // PaddleOCR creates a zero-valued uint8 padding canvas before normalization.
        // Rec normalization is x/255 * 2 - 1, therefore untouched padding must be -1, not 0.
        var data = new float[3 * hw];
        Array.Fill(data, -1f);
        for (var y = 0; y < imgH; y++)
        {
            for (var x = 0; x < resizedWidth; x++)
            {
                var pixel = resized.At<Vec3b>(y, x);
                var offset = y * inputWidth + x;
                data[offset] = pixel.Item0 / 255f * 2f - 1f;
                data[hw + offset] = pixel.Item1 / 255f * 2f - 1f;
                data[2 * hw + offset] = pixel.Item2 / 255f * 2f - 1f;
            }
        }

        var tensor = new DenseTensor<float>(data, [1, 3, imgH, inputWidth]);
        using var results = _recSession.Run([NamedOnnxValue.CreateFromTensor(_recInputName, tensor)]);

        var floatOutputs = results
            .Select(r => TryAsFloatTensor(r))
            .Where(t => t is not null && t.Dimensions.Length == 3 && t.Dimensions[0] >= 1)
            .Cast<Tensor<float>>()
            .ToList();

        if (floatOutputs.Count == 0)
            throw new InvalidOperationException("No rank-3 float output was found in the recognition model.");

        // Prefer the output whose class dimension matches the paired dictionary.
        var output = floatOutputs
            .OrderBy(t => DictionaryClassDistance(t.Dimensions[^1], _dictionary.Count))
            .ThenByDescending(t => t.Dimensions[1])
            .First();

        return _recDecoder.Decode(output, _dictionary);
    }

    private static int DictionaryClassDistance(int classes, int dictionaryCount)
        => Math.Min(Math.Abs(classes - (dictionaryCount + 1)), Math.Abs(classes - (dictionaryCount + 2)));

    private static Tensor<float>? TryAsFloatTensor(DisposableNamedOnnxValue value)
    {
        try { return value.AsTensor<float>(); }
        catch { return null; }
    }

    private static Mat TensorToProbabilityMap(Tensor<float> tensor)
    {
        var dims = tensor.Dimensions.ToArray();
        if (dims.Length is not (3 or 4))
            throw new InvalidOperationException($"Unexpected detection output shape: [{string.Join(',', dims)}]");

        var h = dims[^2];
        var w = dims[^1];
        if (h <= 0 || w <= 0)
            throw new InvalidOperationException("Detection output has invalid spatial dimensions.");

        var all = tensor.ToArray();
        var count = h * w;
        if (all.Length < count)
            throw new InvalidOperationException("Detection output tensor is smaller than its declared shape.");

        var map = new Mat(h, w, MatType.CV_32FC1);
        Marshal.Copy(all, all.Length - count, map.Data, count);
        return map;
    }

    private static Mat CropPerspective(Mat source, Point2f[] unordered, double horizontalPadRatio = 0.12, double verticalPadRatio = 0.06)
    {
        var p = ExpandQuadForRecognition(
            TextDetectionPostProcessor.OrderQuad(unordered),
            source.Width, source.Height, horizontalPadRatio, verticalPadRatio);
        static double Distance(Point2f a, Point2f b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

        var width = Math.Max(Distance(p[0], p[1]), Distance(p[2], p[3]));
        var height = Math.Max(Distance(p[0], p[3]), Distance(p[1], p[2]));
        var dstW = Math.Max(2, (int)Math.Round(width));
        var dstH = Math.Max(2, (int)Math.Round(height));

        var dst = new[]
        {
            new Point2f(0, 0),
            new Point2f(dstW - 1, 0),
            new Point2f(dstW - 1, dstH - 1),
            new Point2f(0, dstH - 1)
        };

        using var matrix = Cv2.GetPerspectiveTransform(p, dst);
        var warped = new Mat();
        Cv2.WarpPerspective(source, warped, matrix, new Size(dstW, dstH), InterpolationFlags.Cubic, BorderTypes.Replicate);

        if (warped.Height / (double)Math.Max(warped.Width, 1) >= 1.5)
        {
            var rotated = new Mat();
            Cv2.Rotate(warped, rotated, RotateFlags.Rotate90Clockwise);
            warped.Dispose();
            return rotated;
        }

        return warped;
    }

    private static Point2f[] ExpandQuadForRecognition(
        Point2f[] ordered, int sourceWidth, int sourceHeight, double horizontalPadRatio, double verticalPadRatio)
    {
        if (ordered.Length < 4 || sourceWidth <= 1 || sourceHeight <= 1) return ordered;

        var cx = ordered.Average(p => (double)p.X);
        var cy = ordered.Average(p => (double)p.Y);
        var minX = ordered.Min(p => (double)p.X);
        var maxX = ordered.Max(p => (double)p.X);
        var minY = ordered.Min(p => (double)p.Y);
        var maxY = ordered.Max(p => (double)p.Y);
        var width = Math.Max(1.0, maxX - minX);
        var height = Math.Max(1.0, maxY - minY);
        var padX = Math.Max(6.0, width * horizontalPadRatio);
        var padY = Math.Max(3.0, height * verticalPadRatio);
        var scaleX = (width + padX * 2.0) / width;
        var scaleY = (height + padY * 2.0) / height;

        return ordered.Select(point => new Point2f(
            (float)Math.Clamp(cx + (point.X - cx) * scaleX, 0, sourceWidth - 1),
            (float)Math.Clamp(cy + (point.Y - cy) * scaleY, 0, sourceHeight - 1))).ToArray();
    }

    private static List<OcrLine> SortReadingOrder(List<OcrLine> source)
    {
        if (source.Count <= 1) return source;

        static double Height(OcrLine line)
        {
            if (line.Polygon.Count < 4) return 10;
            var ys = line.Polygon.Select(p => p[1]).ToArray();
            return Math.Max(1, ys.Max() - ys.Min());
        }

        var pending = source.OrderBy(x => x.CenterY).ThenBy(x => x.CenterX).ToList();
        var rows = new List<List<OcrLine>>();

        foreach (var line in pending)
        {
            List<OcrLine>? bestRow = null;
            var bestDistance = double.MaxValue;
            foreach (var row in rows)
            {
                var meanY = row.Average(x => x.CenterY);
                var tolerance = Math.Max(8, row.Average(Height) * 0.6);
                var distance = Math.Abs(line.CenterY - meanY);
                if (distance <= tolerance && distance < bestDistance)
                {
                    bestDistance = distance;
                    bestRow = row;
                }
            }

            if (bestRow is null)
                rows.Add([line]);
            else
                bestRow.Add(line);
        }

        return rows
            .OrderBy(row => row.Average(x => x.CenterY))
            .SelectMany(row => row.OrderBy(x => x.CenterX))
            .ToList();
    }

    private static IReadOnlyList<string> LoadDictionary(ModelBundle bundle)
    {
        if (bundle.EmbeddedCharacterDictionary is { Count: > 0 })
            return bundle.EmbeddedCharacterDictionary;

        if (bundle.DictionaryPath is null || !File.Exists(bundle.DictionaryPath))
            throw new FileNotFoundException("PP-OCRv6 character dictionary was not found.", bundle.DictionaryPath);

        var lines = File.ReadAllLines(bundle.DictionaryPath, System.Text.Encoding.UTF8).ToList();
        if (lines.Count == 0)
            throw new InvalidOperationException("PP-OCRv6 character dictionary is empty.");
        return lines;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _detSession.Dispose();
        _recSession.Dispose();
        GC.SuppressFinalize(this);
    }
}
