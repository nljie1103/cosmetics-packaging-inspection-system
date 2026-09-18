using System.Globalization;
using System.Text;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

public sealed class LineComparisonService
{
    public double SimilarityThreshold { get; set; } = 0.94;

    public List<LineComparison> Compare(
        IReadOnlyList<OcrLine> templateLines,
        int templateWidth,
        int templateHeight,
        IReadOnlyList<OcrLine> actualLines,
        int actualWidth,
        int actualHeight,
        LocalizationResult localization)
    {
        var remaining = new HashSet<int>(Enumerable.Range(0, actualLines.Count));
        var result = new List<LineComparison>();

        foreach (var template in templateLines.OrderBy(x => x.Index))
        {
            var bestIndex = -1;
            var bestScore = double.NegativeInfinity;
            var bestSimilarity = 0.0;
            var bestGeometry = 0.0;

            foreach (var i in remaining)
            {
                var actual = actualLines[i];
                var similarity = TextSimilarity(template.Text, actual.Text);
                var geometry = GeometrySimilarity(template, templateWidth, templateHeight, actual, actualWidth, actualHeight);
                var combined = 0.72 * similarity + 0.28 * geometry;
                if (combined <= bestScore) continue;
                bestScore = combined;
                bestIndex = i;
                bestSimilarity = similarity;
                bestGeometry = geometry;
            }

            OcrLine? matched = null;
            if (bestIndex >= 0 && bestScore >= 0.42)
            {
                matched = actualLines[bestIndex];
                remaining.Remove(bestIndex);
            }

            var normalizedTemplate = NormalizeText(template.Text);
            var normalizedActual = NormalizeText(matched?.Text ?? string.Empty);
            var exact = normalizedTemplate.Length > 0 && normalizedTemplate == normalizedActual;
            var threshold = normalizedTemplate.Length <= 4 ? 0.995 : SimilarityThreshold;
            var isMatch = matched is not null && (exact || bestSimilarity >= threshold);

            result.Add(new LineComparison
            {
                Index = template.Index,
                TemplateText = template.Text,
                ActualText = matched?.Text ?? "（未识别）",
                Similarity = matched is null ? 0 : bestSimilarity,
                GeometryScore = matched is null ? 0 : bestGeometry,
                TemplateConfidence = template.Confidence,
                ActualConfidence = matched?.Confidence ?? 0,
                IsMatch = isMatch,
                ActualPolygonAligned = matched?.Polygon.Select(p => p.ToArray()).ToList() ?? [],
                ActualPolygonOnSource = matched is null ? [] : LocalizationService.MapAlignedPolygonToSource(matched.Polygon, localization)
            });
        }

        // Unexpected high-confidence extra text is retained as a failed comparison. This catches
        // accidental extra printing without allowing tiny OCR noise to turn every image into NG.
        var next = result.Count + 1;
        foreach (var i in remaining.OrderBy(i => actualLines[i].CenterY).ThenBy(i => actualLines[i].CenterX))
        {
            var actual = actualLines[i];
            if (actual.Confidence < 0.80 || NormalizeText(actual.Text).Length < 2) continue;
            result.Add(new LineComparison
            {
                Index = next++,
                TemplateText = "（模板无此文字）",
                ActualText = actual.Text,
                Similarity = 0,
                GeometryScore = 0,
                TemplateConfidence = 0,
                ActualConfidence = actual.Confidence,
                IsMatch = false,
                ActualPolygonAligned = actual.Polygon.Select(p => p.ToArray()).ToList(),
                ActualPolygonOnSource = LocalizationService.MapAlignedPolygonToSource(actual.Polygon, localization)
            });
        }

        return result;
    }

    public static string NormalizeText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var normalized = input.Normalize(NormalizationForm.FormKC).Trim().ToUpper(CultureInfo.InvariantCulture);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch)) continue;
            sb.Append(ch switch
            {
                '，' => ',', '。' => '.', '：' => ':', '；' => ';', '（' => '(', '）' => ')',
                '【' => '[', '】' => ']', '／' => '/', '－' => '-', '—' => '-', _ => ch
            });
        }
        return sb.ToString();
    }

    public static double TextSimilarity(string? a, string? b)
    {
        var x = NormalizeText(a);
        var y = NormalizeText(b);
        if (x.Length == 0 && y.Length == 0) return 1;
        if (x.Length == 0 || y.Length == 0) return 0;
        if (x == y) return 1;
        var distance = Levenshtein(x, y);
        return Math.Clamp(1.0 - distance / (double)Math.Max(x.Length, y.Length), 0, 1);
    }

    private static double GeometrySimilarity(OcrLine a, int aw, int ah, OcrLine b, int bw, int bh)
    {
        if (aw <= 0 || ah <= 0 || bw <= 0 || bh <= 0) return 0;
        var ax = a.CenterX / aw;
        var ay = a.CenterY / ah;
        var bx = b.CenterX / bw;
        var by = b.CenterY / bh;
        var dx = ax - bx;
        var dy = ay - by;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        return Math.Exp(-distance * 7.0);
    }

    private static int Levenshtein(string a, string b)
    {
        if (a.Length > b.Length) (a, b) = (b, a);
        var previous = new int[a.Length + 1];
        var current = new int[a.Length + 1];
        for (var i = 0; i <= a.Length; i++) previous[i] = i;
        for (var j = 1; j <= b.Length; j++)
        {
            current[0] = j;
            for (var i = 1; i <= a.Length; i++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[i] = Math.Min(Math.Min(current[i - 1] + 1, previous[i] + 1), previous[i - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[a.Length];
    }
}
