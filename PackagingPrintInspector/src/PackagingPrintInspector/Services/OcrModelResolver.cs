using System.Text.Json;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector.Services;

public sealed class OcrModelResolver
{
    public ModelBundle? Resolve(string? preferredRoot = null)
    {
        foreach (var root in AppPaths.GetCandidateModelRoots(preferredRoot))
        {
            try
            {
                var bundle = ResolveFromRoot(root);
                if (bundle is not null && bundle.IsComplete)
                {
                    AppLogger.Info($"OCR models resolved from: {root}");
                    return bundle;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warning($"Model discovery failed under '{root}': {ex.Message}");
            }
        }

        return null;
    }

    public ModelBundle? ResolveFromRoot(string root)
    {
        if (!Directory.Exists(root)) return null;

        var files = EnumerateFilesSafe(root, maxDepth: 5, maxFiles: 12000).ToList();
        var onnx = files.Where(f => f.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase)).ToList();
        if (onnx.Count == 0) return null;

        var det = onnx
            .Select(path => (path, score: ScoreModel(path, "det")))
            .OrderByDescending(x => x.score)
            .ThenBy(x => x.path.Length)
            .FirstOrDefault(x => x.score > 0).path;

        var rec = onnx
            .Select(path => (path, score: ScoreModel(path, "rec")))
            .OrderByDescending(x => x.score)
            .ThenBy(x => x.path.Length)
            .FirstOrDefault(x => x.score > 0).path;

        if (string.IsNullOrWhiteSpace(det) || string.IsNullOrWhiteSpace(rec) || string.Equals(det, rec, StringComparison.OrdinalIgnoreCase))
            return null;

        var recDir = Path.GetDirectoryName(rec)!;
        var detDir = Path.GetDirectoryName(det)!;
        var recConfig = FindConfig(recDir, files);
        var detConfig = FindConfig(detDir, files);

        // Prefer the dictionary embedded in the recognition model's own inference config.
        // Some public/teacher bundles contain both inference.yml and inference.json, and only
        // one of them may carry character_dict. Try all local inference configs before
        // falling back to a standalone *.txt dictionary.
        IReadOnlyList<string>? embedded = null;
        foreach (var config in FindConfigs(recDir, files)
                     .OrderBy(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) ? 0 : 1))
        {
            embedded = TryReadEmbeddedDictionary(config);
            if (embedded is { Count: > 0 }) break;
        }

        string? dictFile = null;
        if (embedded is null || embedded.Count == 0)
        {
            dictFile = FindDictionaryFile(recDir, files);
            if (dictFile is null)
            {
                // Some teacher bundles place one shared dictionary next to det/rec sibling folders.
                var commonRoot = FindCommonParent(detDir, recDir) ?? root;
                dictFile = FindDictionaryFile(commonRoot, files);
            }
        }

        if (dictFile is null && (embedded is null || embedded.Count == 0))
            return null;

        return new ModelBundle
        {
            RootDirectory = root,
            DetectionModelPath = det,
            RecognitionModelPath = rec,
            DictionaryPath = dictFile,
            RecognitionConfigPath = recConfig,
            DetectionConfigPath = detConfig,
            EmbeddedCharacterDictionary = embedded
        };
    }

    private static int ScoreModel(string path, string kind)
    {
        var s = path.Replace('\\', '/').ToLowerInvariant();
        var score = 0;
        if (s.Contains("pp-ocrv6")) score += 120;
        if (s.Contains("medium")) score += 50;
        if (s.Contains($"_{kind}")) score += 120;
        if (s.Contains($"-{kind}")) score += 100;
        if (s.Contains($"/{kind}")) score += 90;
        if (s.Contains($"{kind}-medium")) score += 100;
        var fileName = Path.GetFileName(s);
        if (kind == "det" && fileName == "det.onnx") score += 110;
        if (kind == "rec" && fileName == "rec.onnx") score += 110;
        if (Path.GetFileName(s) == "inference.onnx")
        {
            var parent = Path.GetFileName(Path.GetDirectoryName(s));
            if (parent?.Contains(kind) == true) score += 100;
        }
        if (s.Contains("doc_ori") || s.Contains("textline_ori") || s.Contains("layout") || s.Contains("uvdoc")) score -= 300;
        if (kind == "det" && s.Contains("rec")) score -= 250;
        if (kind == "rec" && s.Contains("det")) score -= 250;
        return score;
    }

    private static string? FindConfig(string modelDir, IReadOnlyCollection<string> allFiles)
        => FindConfigs(modelDir, allFiles).FirstOrDefault();

    private static IReadOnlyList<string> FindConfigs(string modelDir, IReadOnlyCollection<string> allFiles)
        => allFiles
            .Where(f => IsUnder(f, modelDir))
            .Where(f => Path.GetFileName(f).Equals("inference.json", StringComparison.OrdinalIgnoreCase)
                     || Path.GetFileName(f).Equals("inference.yml", StringComparison.OrdinalIgnoreCase)
                     || Path.GetFileName(f).Equals("inference.yaml", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f).StartsWith("inference", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(f => Path.GetExtension(f).Equals(".yml", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(f => f.Length)
            .ToList();

    private static string? FindDictionaryFile(string searchRoot, IReadOnlyCollection<string> allFiles)
    {
        return allFiles
            .Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .Where(f => IsUnder(f, searchRoot) || IsUnder(f, Directory.GetParent(searchRoot)?.FullName ?? searchRoot))
            .Select(f => (path: f, score: ScoreDictionary(f)))
            .Where(x => x.score > 0)
            .OrderByDescending(x => x.score)
            .ThenBy(x => x.path.Length)
            .Select(x => x.path)
            .FirstOrDefault();
    }

    private static int ScoreDictionary(string path)
    {
        var s = path.Replace('\\', '/').ToLowerInvariant();
        var score = 0;
        if (s.Contains("ppocrv6")) score += 120;
        if (s.Contains("dict")) score += 80;
        if (s.Contains("keys")) score += 70;
        if (s.Contains("char")) score += 30;
        if (s.Contains("readme") || s.Contains("license")) score -= 200;
        return score;
    }

    private static IReadOnlyList<string>? TryReadEmbeddedDictionary(string? configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath)) return null;
        try
        {
            if (configPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(configPath));
                var found = FindStringArray(document.RootElement, "character_dict");
                if (found is { Count: > 0 }) return found;
            }

            if (configPath.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)
                || configPath.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase))
            {
                var lines = File.ReadAllLines(configPath);
                for (var i = 0; i < lines.Length; i++)
                {
                    var trimmed = lines[i].Trim();
                    if (!trimmed.StartsWith("character_dict:", StringComparison.OrdinalIgnoreCase)) continue;

                    var baseIndent = lines[i].TakeWhile(char.IsWhiteSpace).Count();
                    var chars = new List<string>();
                    for (var j = i + 1; j < lines.Length; j++)
                    {
                        var line = lines[j];
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var indent = line.TakeWhile(char.IsWhiteSpace).Count();
                        var t = line.Trim();
                        if (indent <= baseIndent && !t.StartsWith("-")) break;
                        if (!t.StartsWith("-")) continue;
                        var value = t[1..].Trim();
                        if (value.Length >= 2 && value.StartsWith('\'') && value.EndsWith('\''))
                        {
                            // YAML single-quoted scalars escape an apostrophe as two apostrophes.
                            value = value[1..^1].Replace("''", "'");
                        }
                        else if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
                        {
                            value = value[1..^1];
                            value = value.Replace("\\\\", "\\", StringComparison.Ordinal);
                            value = value.Replace("\\\"", "\"", StringComparison.Ordinal);
                            value = value.Replace("\\n", "\n", StringComparison.Ordinal);
                            value = value.Replace("\\t", "\t", StringComparison.Ordinal);
                        }
                        chars.Add(value);
                    }

                    if (chars.Count > 0) return chars;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warning($"Failed to read embedded OCR dictionary from '{configPath}': {ex.Message}");
        }

        return null;
    }

    private static List<string>? FindStringArray(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(propertyName) && property.Value.ValueKind == JsonValueKind.Array)
                {
                    return property.Value.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString() ?? string.Empty)
                        .ToList();
                }

                var nested = FindStringArray(property.Value, propertyName);
                if (nested is { Count: > 0 }) return nested;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindStringArray(item, propertyName);
                if (nested is { Count: > 0 }) return nested;
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, int maxDepth, int maxFiles)
    {
        var queue = new Queue<(string path, int depth)>();
        queue.Enqueue((root, 0));
        var yielded = 0;

        while (queue.Count > 0 && yielded < maxFiles)
        {
            var (path, depth) = queue.Dequeue();
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(path); }
            catch { continue; }

            foreach (var file in files)
            {
                yield return file;
                yielded++;
                if (yielded >= maxFiles) yield break;
            }

            if (depth >= maxDepth) continue;
            IEnumerable<string> dirs;
            try { dirs = Directory.EnumerateDirectories(path); }
            catch { continue; }

            foreach (var dir in dirs)
            {
                var name = Path.GetFileName(dir).ToLowerInvariant();
                if (name is ".git" or "bin" or "obj" or "node_modules" or "publish" or "$recycle.bin" or "system volume information")
                    continue;
                queue.Enqueue((dir, depth + 1));
            }
        }
    }

    private static bool IsUnder(string path, string root)
    {
        try
        {
            var fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string? FindCommonParent(string a, string b)
    {
        var aParts = Path.GetFullPath(a).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        var bParts = Path.GetFullPath(b).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        var count = Math.Min(aParts.Length, bParts.Length);
        var common = new List<string>();
        for (var i = 0; i < count; i++)
        {
            if (!string.Equals(aParts[i], bParts[i], StringComparison.OrdinalIgnoreCase)) break;
            common.Add(aParts[i]);
        }
        if (common.Count == 0) return null;
        var prefix = Path.GetPathRoot(Path.GetFullPath(a)) ?? string.Empty;
        var rest = common.Skip(prefix.TrimEnd(Path.DirectorySeparatorChar).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length);
        return rest.Aggregate(prefix, Path.Combine);
    }
}
