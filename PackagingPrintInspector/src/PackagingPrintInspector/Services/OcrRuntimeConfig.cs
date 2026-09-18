using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

/// <summary>
/// Runtime preprocessing/postprocessing parameters paired with the exported PaddleOCR models.
/// Defaults match the official PP-OCRv6 medium inference configuration, while values are
/// overridden from the model's own inference.yml / inference.json whenever available.
/// </summary>
public sealed class OcrRuntimeConfig
{
    public double DetThreshold { get; init; } = 0.20;
    public double DetBoxThreshold { get; init; } = 0.45;
    public double DetUnclipRatio { get; init; } = 1.40;
    public int DetMaxCandidates { get; init; } = 3000;
    public int DetLimitSideLength { get; init; } = 960;

    public float[] DetMean { get; init; } = [0.485f, 0.456f, 0.406f];
    public float[] DetStd { get; init; } = [0.229f, 0.224f, 0.225f];
    public float DetScale { get; init; } = 1f / 255f;

    public int RecNominalHeight { get; init; } = 48;
    public int RecNominalWidth { get; init; } = 320;
    public int RecMaxWidth { get; init; } = 3200;

    public static OcrRuntimeConfig Load(ModelBundle bundle)
    {
        var config = new Mutable();
        TryApply(bundle.DetectionConfigPath, config, isDetection: true);
        TryApply(bundle.RecognitionConfigPath, config, isDetection: false);
        var result = config.ToImmutable();

        AppLogger.Info(
            $"OCR runtime config: det(thresh={result.DetThreshold:0.###}, box={result.DetBoxThreshold:0.###}, " +
            $"unclip={result.DetUnclipRatio:0.###}, max={result.DetMaxCandidates}, limit={result.DetLimitSideLength}), " +
            $"rec(shape=3x{result.RecNominalHeight}x{result.RecNominalWidth}, maxWidth={result.RecMaxWidth})");
        return result;
    }

    private static void TryApply(string? path, Mutable config, bool isDetection)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
        try
        {
            if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                ApplyJson(path, config, isDetection);
            else
                ApplyYaml(path, config, isDetection);
        }
        catch (Exception ex)
        {
            // Configuration parsing is intentionally best effort; official defaults remain valid
            // for the published PP-OCRv6 medium models.
            AppLogger.Warning($"Unable to parse OCR inference config '{path}': {ex.Message}");
        }
    }

    private static void ApplyJson(string path, Mutable config, bool isDetection)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;

        if (isDetection)
        {
            if (TryFindNumber(root, "thresh", out var v)) config.DetThreshold = v;
            if (TryFindNumber(root, "box_thresh", out v)) config.DetBoxThreshold = v;
            if (TryFindNumber(root, "unclip_ratio", out v)) config.DetUnclipRatio = v;
            if (TryFindNumber(root, "max_candidates", out v)) config.DetMaxCandidates = (int)Math.Round(v);

            if (TryFindNumberArray(root, "mean", 3, out var mean)) config.DetMean = mean.Select(x => (float)x).ToArray();
            if (TryFindNumberArray(root, "std", 3, out var std)) config.DetStd = std.Select(x => (float)x).ToArray();
        }
        else
        {
            if (TryFindNumberArray(root, "image_shape", 3, out var shape))
            {
                if (shape[1] > 0) config.RecNominalHeight = (int)Math.Round(shape[1]);
                if (shape[2] > 0) config.RecNominalWidth = (int)Math.Round(shape[2]);
            }
        }
    }

    private static void ApplyYaml(string path, Mutable config, bool isDetection)
    {
        var lines = File.ReadAllLines(path);
        if (isDetection)
        {
            // Values are scoped to the PostProcess block so a similarly named training key does not win.
            var post = SliceTopLevelBlock(lines, "PostProcess:");
            if (TryReadScalar(post, "thresh", out var v)) config.DetThreshold = v;
            if (TryReadScalar(post, "box_thresh", out v)) config.DetBoxThreshold = v;
            if (TryReadScalar(post, "unclip_ratio", out v)) config.DetUnclipRatio = v;
            if (TryReadScalar(post, "max_candidates", out v)) config.DetMaxCandidates = (int)Math.Round(v);

            // Read the inference NormalizeImage block when present.
            var normalizeStart = Array.FindIndex(lines, l => l.TrimStart().StartsWith("- NormalizeImage:", StringComparison.Ordinal));
            if (normalizeStart >= 0)
            {
                if (TryReadSequence(lines, normalizeStart, "mean", 3, out var mean)) config.DetMean = mean.Select(x => (float)x).ToArray();
                if (TryReadSequence(lines, normalizeStart, "std", 3, out var std)) config.DetStd = std.Select(x => (float)x).ToArray();
                if (TryReadExpressionScalar(lines, normalizeStart, "scale", out var scale)) config.DetScale = (float)scale;
            }
        }
        else
        {
            var recStart = Array.FindIndex(lines, l => l.TrimStart().StartsWith("- RecResizeImg:", StringComparison.Ordinal));
            if (recStart >= 0 && TryReadSequence(lines, recStart, "image_shape", 3, out var shape))
            {
                if (shape[1] > 0) config.RecNominalHeight = (int)Math.Round(shape[1]);
                if (shape[2] > 0) config.RecNominalWidth = (int)Math.Round(shape[2]);
            }

            // HPI configuration for PP-OCRv6 medium documents a dynamic width up to 3200.
            // Read the largest 4-D shape width as an upper bound when such shapes are embedded.
            var hpiLines = lines.TakeWhile(l => !string.Equals(l.Trim(), "PreProcess:", StringComparison.OrdinalIgnoreCase));
            var widths = Regex.Matches(string.Join('\n', hpiLines), @"(?m)^\s*-\s*(\d+)\s*$")
                .Select(m => int.TryParse(m.Groups[1].Value, out var n) ? n : 0)
                .Where(n => n >= 320 && n <= 10000)
                .ToList();
            if (widths.Count > 0) config.RecMaxWidth = Math.Max(config.RecNominalWidth, widths.Max());
        }
    }

    private static string[] SliceTopLevelBlock(string[] lines, string heading)
    {
        var start = Array.FindIndex(lines, l => string.Equals(l.Trim(), heading, StringComparison.OrdinalIgnoreCase));
        if (start < 0) return [];
        var list = new List<string>();
        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!string.IsNullOrWhiteSpace(line) && line.TakeWhile(char.IsWhiteSpace).Count() == 0)
                break;
            list.Add(line);
        }
        return list.ToArray();
    }

    private static bool TryReadScalar(IEnumerable<string> lines, string key, out double value)
    {
        foreach (var line in lines)
        {
            var match = Regex.Match(line, $@"^\s*{Regex.Escape(key)}\s*:\s*([^#\s]+)", RegexOptions.IgnoreCase);
            if (!match.Success) continue;
            if (TryParseNumericExpression(match.Groups[1].Value, out value)) return true;
        }
        value = 0;
        return false;
    }

    private static bool TryReadExpressionScalar(string[] lines, int start, string key, out double value)
    {
        var end = Math.Min(lines.Length, start + 30);
        for (var i = start; i < end; i++)
        {
            var match = Regex.Match(lines[i], $@"^\s*{Regex.Escape(key)}\s*:\s*([^#\s]+)", RegexOptions.IgnoreCase);
            if (match.Success && TryParseNumericExpression(match.Groups[1].Value, out value)) return true;
        }
        value = 0;
        return false;
    }

    private static bool TryReadSequence(string[] lines, int start, string key, int count, out double[] values)
    {
        values = [];
        var keyIndex = -1;
        var end = Math.Min(lines.Length, start + 50);
        for (var i = start; i < end; i++)
        {
            if (Regex.IsMatch(lines[i], $@"^\s*{Regex.Escape(key)}\s*:\s*$", RegexOptions.IgnoreCase))
            {
                keyIndex = i;
                break;
            }
        }
        if (keyIndex < 0) return false;

        var list = new List<double>();
        for (var i = keyIndex + 1; i < lines.Length && list.Count < count; i++)
        {
            var t = lines[i].Trim();
            if (!t.StartsWith('-')) break;
            if (!TryParseNumericExpression(t[1..].Trim(), out var number)) break;
            list.Add(number);
        }
        if (list.Count != count) return false;
        values = list.ToArray();
        return true;
    }

    private static bool TryParseNumericExpression(string raw, out double value)
    {
        raw = raw.Trim().Trim('"', '\'');
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return true;

        // Paddle configs commonly use values such as "1./255.".
        var parts = raw.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2
            && double.TryParse(parts[0].TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
            && double.TryParse(parts[1].TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
            && Math.Abs(b) > double.Epsilon)
        {
            value = a / b;
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryFindNumber(JsonElement element, string name, out double value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDouble(out value)) return true;
                    if (property.Value.ValueKind == JsonValueKind.String && TryParseNumericExpression(property.Value.GetString() ?? "", out value)) return true;
                }
                if (TryFindNumber(property.Value, name, out value)) return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (TryFindNumber(item, name, out value)) return true;
        }
        value = 0;
        return false;
    }

    private static bool TryFindNumberArray(JsonElement element, string name, int minCount, out double[] values)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.Array)
                {
                    var list = new List<double>();
                    foreach (var item in property.Value.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out var number)) list.Add(number);
                    }
                    if (list.Count >= minCount)
                    {
                        values = list.ToArray();
                        return true;
                    }
                }
                if (TryFindNumberArray(property.Value, name, minCount, out values)) return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                if (TryFindNumberArray(item, name, minCount, out values)) return true;
        }
        values = [];
        return false;
    }

    private sealed class Mutable
    {
        public double DetThreshold = 0.20;
        public double DetBoxThreshold = 0.45;
        public double DetUnclipRatio = 1.40;
        public int DetMaxCandidates = 3000;
        public int DetLimitSideLength = 960;
        public float[] DetMean = [0.485f, 0.456f, 0.406f];
        public float[] DetStd = [0.229f, 0.224f, 0.225f];
        public float DetScale = 1f / 255f;
        public int RecNominalHeight = 48;
        public int RecNominalWidth = 320;
        public int RecMaxWidth = 3200;

        public OcrRuntimeConfig ToImmutable() => new()
        {
            DetThreshold = DetThreshold,
            DetBoxThreshold = DetBoxThreshold,
            DetUnclipRatio = DetUnclipRatio,
            DetMaxCandidates = DetMaxCandidates,
            DetLimitSideLength = DetLimitSideLength,
            DetMean = DetMean,
            DetStd = DetStd,
            DetScale = DetScale,
            RecNominalHeight = RecNominalHeight,
            RecNominalWidth = RecNominalWidth,
            RecMaxWidth = RecMaxWidth
        };
    }
}
