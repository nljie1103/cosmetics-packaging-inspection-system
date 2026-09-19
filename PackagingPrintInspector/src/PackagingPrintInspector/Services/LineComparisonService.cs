using System.Globalization;
using System.Text;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Services;

public sealed class LineComparisonService
{
    public double SimilarityThreshold { get; set; } = 0.94;

    public List<LineComparison> Compare(
        IReadOnlyList<OcrLine> templateLines,
        IReadOnlyList<LogicalFieldExpectation> logicalFields,
        IReadOnlyList<ReferenceExpectation> referenceExpectations,
        int templateWidth,
        int templateHeight,
        IReadOnlyList<OcrLine> actualLines,
        int actualWidth,
        int actualHeight,
        LocalizationResult localization,
        IReadOnlyList<OcrLine>? guidedLines = null)
    {
        var remaining = new HashSet<int>(Enumerable.Range(0, actualLines.Count));
        var guidedByTemplateIndex = (guidedLines ?? [])
            .GroupBy(x => x.Index)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Confidence).First());
        var result = new List<LineComparison>();

        // 1) Compare visual-template text. Free-form Det+Rec remains the primary observation
        // because its detector produces tight, text-shaped crops. Template-guided Rec is a
        // conservative fallback only for missing/clipped observations (for example "箱数/" -> "数").
        // Never let a worse guided read override a good free-form read.
        foreach (var template in templateLines.OrderBy(x => x.Index))
        {
            var expectedText = template.EffectiveText;
            var free = FindBestFreeObservation(
                template, expectedText, templateWidth, templateHeight,
                actualLines, actualWidth, actualHeight, remaining);

            guidedByTemplateIndex.TryGetValue(template.Index, out var guided);
            var guidedSimilarity = guided is null ? 0.0 : TextSimilarity(expectedText, guided.Text);

            var useGuided = ShouldUseGuidedFallback(
                expectedText, free.Line, free.Similarity, free.Geometry, guided, guidedSimilarity);

            OcrLine? matched;
            double bestSimilarity;
            double bestGeometry;
            string comparisonKind;

            if (useGuided && guided is not null)
            {
                matched = guided;
                bestSimilarity = guidedSimilarity;
                bestGeometry = 1.0;
                comparisonKind = "visual_text_guided_fallback";
                if (free.Index >= 0)
                    remaining.Remove(free.Index);
                else
                    ConsumeNearestFreeObservation(template, templateWidth, templateHeight, actualLines, actualWidth, actualHeight, remaining);
            }
            else if (free.Line is not null)
            {
                matched = free.Line;
                bestSimilarity = free.Similarity;
                bestGeometry = free.Geometry;
                comparisonKind = guided is null ? "visual_text" : "visual_text_free_preferred";
                remaining.Remove(free.Index);
            }
            else if (guided is not null)
            {
                matched = guided;
                bestSimilarity = guidedSimilarity;
                bestGeometry = 1.0;
                comparisonKind = "visual_text_guided_fallback";
                ConsumeNearestFreeObservation(template, templateWidth, templateHeight, actualLines, actualWidth, actualHeight, remaining);
            }
            else
            {
                matched = null;
                bestSimilarity = 0;
                bestGeometry = 0;
                comparisonKind = "visual_text";
            }

            var normalizedTemplate = NormalizeText(expectedText);
            var normalizedActual = NormalizeText(matched?.Text ?? string.Empty);
            var exact = normalizedTemplate.Length > 0 && AreEquivalentFixedLabels(normalizedTemplate, normalizedActual);
            var threshold = normalizedTemplate.Length <= 4 ? 0.995 : SimilarityThreshold;
            var isMatch = matched is not null && (exact || bestSimilarity >= threshold);

            result.Add(new LineComparison
            {
                Index = result.Count + 1,
                TemplateText = expectedText,
                ActualText = matched?.Text ?? "（未识别）",
                Similarity = matched is null ? 0 : (exact ? 1.0 : bestSimilarity),
                GeometryScore = matched is null ? 0 : bestGeometry,
                TemplateConfidence = template.Confidence,
                ActualConfidence = matched?.Confidence ?? 0,
                IsMatch = isMatch,
                ComparisonKind = comparisonKind,
                ActualPolygonAligned = matched?.Polygon.Select(p => p.ToArray()).ToList() ?? [],
                ActualPolygonOnSource = matched is null ? [] : LocalizationService.MapAlignedPolygonToSource(matched.Polygon, localization)
            });
        }

        // 2) Compare logical fields that were manually merged in the template manager.
        // For example two OCR lines "箱数/" + "重量" can represent one business field "箱数/重量".
        foreach (var field in logicalFields)
        {
            var sourcePoints = field.SourceLines.SelectMany(x => x.Polygon).Where(p => p.Length >= 2).ToList();
            var hybridSelected = new List<OcrLine>();
            foreach (var sourceLine in field.SourceLines.OrderBy(x => x.CenterY).ThenBy(x => x.CenterX))
            {
                var expectedPart = sourceLine.EffectiveText;
                var freePart = FindBestFreeObservation(
                    sourceLine, expectedPart, templateWidth, templateHeight,
                    actualLines, actualWidth, actualHeight, remaining);
                guidedByTemplateIndex.TryGetValue(sourceLine.Index, out var guidedPart);
                var guidedPartSimilarity = guidedPart is null ? 0.0 : TextSimilarity(expectedPart, guidedPart.Text);
                var useGuidedPart = ShouldUseGuidedFallback(
                    expectedPart, freePart.Line, freePart.Similarity, freePart.Geometry, guidedPart, guidedPartSimilarity);

                if (useGuidedPart && guidedPart is not null)
                {
                    hybridSelected.Add(guidedPart);
                    if (freePart.Index >= 0) remaining.Remove(freePart.Index);
                    else ConsumeNearestFreeObservation(sourceLine, templateWidth, templateHeight, actualLines, actualWidth, actualHeight, remaining);
                }
                else if (freePart.Line is not null)
                {
                    hybridSelected.Add(freePart.Line);
                    remaining.Remove(freePart.Index);
                }
                else if (guidedPart is not null)
                {
                    hybridSelected.Add(guidedPart);
                    ConsumeNearestFreeObservation(sourceLine, templateWidth, templateHeight, actualLines, actualWidth, actualHeight, remaining);
                }
            }

            hybridSelected = hybridSelected
                .OrderBy(x => x.CenterY)
                .ThenBy(x => x.CenterX)
                .ToList();

            var selectedIndexes = new List<int>();
            if (hybridSelected.Count == 0 && sourcePoints.Count > 0 && templateWidth > 0 && templateHeight > 0)
            {
                var minX = sourcePoints.Min(p => p[0]) / templateWidth;
                var maxX = sourcePoints.Max(p => p[0]) / templateWidth;
                var minY = sourcePoints.Min(p => p[1]) / templateHeight;
                var maxY = sourcePoints.Max(p => p[1]) / templateHeight;
                var padX = Math.Max(0.025, (maxX - minX) * 0.35);
                var padY = Math.Max(0.025, (maxY - minY) * 0.35);

                foreach (var i in remaining)
                {
                    var actual = actualLines[i];
                    var x = actual.CenterX / Math.Max(1, actualWidth);
                    var y = actual.CenterY / Math.Max(1, actualHeight);
                    if (x >= minX - padX && x <= maxX + padX && y >= minY - padY && y <= maxY + padY)
                        selectedIndexes.Add(i);
                }
            }

            // Fallback: use the closest N OCR lines to the logical-field center if the region gate
            // was too strict because of slight rectification differences.
            if (hybridSelected.Count == 0 && selectedIndexes.Count == 0 && field.SourceLines.Count > 0)
            {
                var cx = field.SourceLines.Average(x => x.CenterX) / Math.Max(1, templateWidth);
                var cy = field.SourceLines.Average(x => x.CenterY) / Math.Max(1, templateHeight);
                selectedIndexes = remaining
                    .Select(i => new
                    {
                        Index = i,
                        Distance = Math.Sqrt(
                            Math.Pow(actualLines[i].CenterX / Math.Max(1, actualWidth) - cx, 2) +
                            Math.Pow(actualLines[i].CenterY / Math.Max(1, actualHeight) - cy, 2))
                    })
                    .Where(x => x.Distance < 0.12)
                    .OrderBy(x => x.Distance)
                    .Take(Math.Max(1, field.SourceLines.Count))
                    .Select(x => x.Index)
                    .ToList();
            }

            var selected = hybridSelected.Count > 0
                ? hybridSelected
                : selectedIndexes
                    .Distinct()
                    .Select(i => actualLines[i])
                    .OrderBy(x => x.CenterY)
                    .ThenBy(x => x.CenterX)
                    .ToList();

            if (hybridSelected.Count == 0)
            {
                foreach (var i in selectedIndexes) remaining.Remove(i);
            }

            var actualText = selected.Count == 0 ? "（未识别）" : string.Concat(selected.Select(x => x.Text));
            var similarity = selected.Count == 0 ? 0 : TextSimilarity(field.Text, actualText);
            var isMatch = selected.Count > 0 && similarity >= SimilarityThreshold;
            var alignedPolygon = selected.SelectMany(x => x.Polygon).Select(p => p.ToArray()).ToList();

            result.Add(new LineComparison
            {
                Index = result.Count + 1,
                TemplateText = field.Text,
                ActualText = actualText,
                Similarity = similarity,
                GeometryScore = selected.Count > 0 ? 1 : 0,
                TemplateConfidence = field.SourceLines.Count == 0 ? 1 : field.SourceLines.Average(x => x.Confidence),
                ActualConfidence = selected.Count == 0 ? 0 : selected.Average(x => x.Confidence),
                IsMatch = isMatch,
                ComparisonKind = "logical_field",
                ActualPolygonAligned = alignedPolygon,
                ActualPolygonOnSource = alignedPolygon.Count == 0 ? [] : LocalizationService.MapAlignedPolygonToSource(alignedPolygon, localization)
            });
        }

        // 3) Compare reference-text key/value facts from extra PDF regions.
        // Example: "生产日期：20260711" in the design-sheet reference area means that the
        // physical label is expected to contain value 20260711 next to its production-date label.
        foreach (var expectation in referenceExpectations)
        {
            var bestIndex = -1;
            var bestSimilarity = 0.0;

            foreach (var i in remaining)
            {
                var similarity = ExpectedValueSimilarity(expectation.ExpectedValue, actualLines[i].Text);
                if (similarity <= bestSimilarity) continue;
                bestSimilarity = similarity;
                bestIndex = i;
            }

            OcrLine? matched = null;
            var threshold = NormalizeText(expectation.ExpectedValue).Length <= 4 ? 0.995 : SimilarityThreshold;
            if (bestIndex >= 0 && bestSimilarity >= Math.Max(0.60, threshold - 0.20))
            {
                matched = actualLines[bestIndex];
                remaining.Remove(bestIndex);
            }

            var isMatch = matched is not null && bestSimilarity >= threshold;
            result.Add(new LineComparison
            {
                Index = result.Count + 1,
                TemplateText = $"{expectation.Key}：{expectation.ExpectedValue}",
                ActualText = matched?.Text ?? "（未识别）",
                Similarity = matched is null ? 0 : bestSimilarity,
                GeometryScore = 0,
                TemplateConfidence = 1,
                ActualConfidence = matched?.Confidence ?? 0,
                IsMatch = isMatch,
                ComparisonKind = "reference_value",
                ActualPolygonAligned = matched?.Polygon.Select(p => p.ToArray()).ToList() ?? [],
                ActualPolygonOnSource = matched is null ? [] : LocalizationService.MapAlignedPolygonToSource(matched.Polygon, localization)
            });
        }

        // 4) Any remaining high-confidence text is truly unexpected after fixed and reference values
        // have both had a chance to consume their OCR observations.
        foreach (var i in remaining.OrderBy(i => actualLines[i].CenterY).ThenBy(i => actualLines[i].CenterX))
        {
            var actual = actualLines[i];
            if (actual.Confidence < 0.80 || NormalizeText(actual.Text).Length < 2) continue;
            result.Add(new LineComparison
            {
                Index = result.Count + 1,
                TemplateText = "（模板无此文字）",
                ActualText = actual.Text,
                Similarity = 0,
                GeometryScore = 0,
                TemplateConfidence = 0,
                ActualConfidence = actual.Confidence,
                IsMatch = false,
                ComparisonKind = "unexpected_text",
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
        if (AreEquivalentFixedLabels(x, y)) return 1;
        var distance = Levenshtein(x, y);
        return Math.Clamp(1.0 - distance / (double)Math.Max(x.Length, y.Length), 0, 1);
    }

    private static double ExpectedValueSimilarity(string expected, string actual)
    {
        var x = NormalizeText(expected);
        var y = NormalizeText(actual);
        if (x.Length == 0 || y.Length == 0) return 0;
        if (x == y) return 1;
        // OCR may occasionally return a key and value in one line. If the expected batch value is
        // present verbatim in that OCR line, it is still a valid match.
        if (y.Contains(x, StringComparison.Ordinal)) return 1;
        return TextSimilarity(x, y);
    }

    private static bool AreEquivalentFixedLabels(string x, string y)
    {
        if (x == y) return true;
        // Decorative trailing separators are common in packaging labels and are inconsistently
        // included by OCR detection boxes. "箱数" and "箱数/" should therefore be equivalent,
        // while "箱数" and "数" must remain different.
        return TrimTerminalDecorativePunctuation(x) == TrimTerminalDecorativePunctuation(y);
    }

    private static string TrimTerminalDecorativePunctuation(string value)
        => value.TrimEnd('/', ':', ';', ',', '.', '·', '-', '_');

    private static FreeObservation FindBestFreeObservation(
        OcrLine template, string expectedText, int templateWidth, int templateHeight,
        IReadOnlyList<OcrLine> actualLines, int actualWidth, int actualHeight, HashSet<int> remaining)
    {
        var best = new FreeObservation(-1, null, 0, 0, double.NegativeInfinity);
        foreach (var i in remaining)
        {
            var actual = actualLines[i];
            var similarity = TextSimilarity(expectedText, actual.Text);
            var geometry = GeometrySimilarity(template, templateWidth, templateHeight, actual, actualWidth, actualHeight);
            var combined = 0.72 * similarity + 0.28 * geometry;
            if (combined <= best.Combined) continue;
            best = new FreeObservation(i, actual, similarity, geometry, combined);
        }

        return best.Index >= 0 && best.Combined >= 0.42
            ? best
            : new FreeObservation(-1, null, 0, 0, double.NegativeInfinity);
    }

    private static bool ShouldUseGuidedFallback(
        string expectedText, OcrLine? free, double freeSimilarity, double freeGeometry,
        OcrLine? guided, double guidedSimilarity)
    {
        if (guided is null) return false;
        if (free is null) return true;

        var expected = NormalizeText(expectedText);
        var freeText = NormalizeText(free.Text);
        var guidedText = NormalizeText(guided.Text);
        if (expected.Length == 0) return false;

        // A good detector-produced observation wins. This is the important guard against
        // table borders/noisy guided crops turning correct strings into false NG results.
        if (AreEquivalentFixedLabels(expected, freeText)) return false;

        var guidedEquivalent = AreEquivalentFixedLabels(expected, guidedText);
        var freeLooksClipped = LooksLikeClippedRecognition(expected, freeText);
        var freeWeak = free.Confidence < 0.55 || freeGeometry < 0.45;

        if (freeLooksClipped && guidedSimilarity >= freeSimilarity + 0.08 && guided.Confidence >= 0.45)
            return true;

        if (freeWeak && (guidedEquivalent || guidedSimilarity >= freeSimilarity + 0.15) && guided.Confidence >= 0.50)
            return true;

        return false;
    }

    private static bool LooksLikeClippedRecognition(string expected, string actual)
    {
        if (string.IsNullOrEmpty(actual) || actual.Length >= expected.Length) return false;
        if (expected.Contains(actual, StringComparison.Ordinal)) return true;
        return actual.Length <= Math.Max(1, (int)Math.Floor(expected.Length * 0.60));
    }

    private readonly record struct FreeObservation(
        int Index, OcrLine? Line, double Similarity, double Geometry, double Combined);

    private static void ConsumeNearestFreeObservation(
        OcrLine template, int templateWidth, int templateHeight,
        IReadOnlyList<OcrLine> actualLines, int actualWidth, int actualHeight, HashSet<int> remaining)
    {
        if (remaining.Count == 0) return;
        var nearest = remaining
            .Select(i => new
            {
                Index = i,
                Geometry = GeometrySimilarity(template, templateWidth, templateHeight, actualLines[i], actualWidth, actualHeight)
            })
            .OrderByDescending(x => x.Geometry)
            .FirstOrDefault();
        if (nearest is not null && nearest.Geometry >= 0.55)
            remaining.Remove(nearest.Index);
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
