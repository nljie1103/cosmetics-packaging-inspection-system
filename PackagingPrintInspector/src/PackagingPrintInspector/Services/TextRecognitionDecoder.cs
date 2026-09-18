using Microsoft.ML.OnnxRuntime.Tensors;

namespace PackagingPrintInspector.Services;

public sealed class TextRecognitionDecoder
{
    public (string Text, double Confidence) Decode(Tensor<float> output, IReadOnlyList<string> baseDictionary)
    {
        var dims = output.Dimensions.ToArray();
        if (dims.Length != 3 || dims[0] < 1)
            throw new InvalidOperationException($"Unexpected recognition output shape: [{string.Join(',', dims)}]");

        var timeSteps = dims[1];
        var classes = dims[2];
        var dictionary = PrepareDictionary(baseDictionary, classes);

        var chars = new List<string>();
        var confidences = new List<double>();
        var previous = -1;

        for (var t = 0; t < timeSteps; t++)
        {
            var bestIndex = 0;
            var bestValue = float.NegativeInfinity;
            double sumExp = 0;
            var needsSoftmax = false;

            for (var c = 0; c < classes; c++)
            {
                var value = output[0, t, c];
                if (value < 0 || value > 1.0001f) needsSoftmax = true;
                if (value > bestValue)
                {
                    bestValue = value;
                    bestIndex = c;
                }
            }

            double confidence;
            if (needsSoftmax)
            {
                var max = bestValue;
                for (var c = 0; c < classes; c++)
                    sumExp += Math.Exp(output[0, t, c] - max);
                confidence = 1.0 / Math.Max(sumExp, double.Epsilon);
            }
            else
            {
                confidence = Math.Clamp(bestValue, 0, 1);
            }

            // PP-OCR CTC: index 0 is blank. Repeated consecutive tokens are collapsed.
            if (bestIndex != 0 && bestIndex != previous)
            {
                var charIndex = bestIndex - 1;
                if (charIndex >= 0 && charIndex < dictionary.Count)
                {
                    chars.Add(dictionary[charIndex]);
                    confidences.Add(confidence);
                }
            }

            previous = bestIndex;
        }

        var text = string.Concat(chars);
        var avg = confidences.Count == 0 ? 0 : confidences.Average();
        return (text, avg);
    }

    private static IReadOnlyList<string> PrepareDictionary(IReadOnlyList<string> source, int classCount)
    {
        var chars = source.ToList();

        // Official PaddleOCR BaseRecLabelDecode adds a space when use_space_char=True,
        // then CTCLabelDecode prepends the blank token. PP-OCRv6 medium uses use_space_char=True.
        if (classCount == chars.Count + 2 && !chars.Contains(" "))
            chars.Add(" ");

        if (classCount != chars.Count + 1)
        {
            throw new InvalidOperationException(
                $"Recognition dictionary does not match model output. Model classes={classCount}, " +
                $"dictionary chars={chars.Count}. Expected classes = chars + 1 CTC blank. " +
                "Please keep the PP-OCRv6 recognition model and its own ppocrv6 dictionary/config together.");
        }

        return chars;
    }
}
