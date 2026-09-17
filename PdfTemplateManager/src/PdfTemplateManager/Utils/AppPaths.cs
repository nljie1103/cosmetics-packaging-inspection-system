namespace PdfTemplateManager.Utils;

public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string ProjectRoot
    {
        get
        {
            var dir = new DirectoryInfo(BaseDirectory);
            for (var i = 0; i < 7 && dir is not null; i++, dir = dir.Parent)
            {
                try
                {
                    if (dir.GetFiles("PdfTemplateManager.sln", SearchOption.TopDirectoryOnly).Length > 0)
                        return dir.FullName;
                }
                catch
                {
                    // Continue walking upward.
                }
            }

            return BaseDirectory;
        }
    }

    public static string LogsDirectory => EnsureWritableDirectory(
        Path.Combine(ProjectRoot, "logs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PdfTemplateManager", "logs"));

    public static string OutputDirectory => EnsureWritableDirectory(
        Path.Combine(ProjectRoot, "output"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PdfTemplateManager", "output"));

    public static IEnumerable<string> GetCandidateModelRoots(string? userSelectedRoot = null)
    {
        var roots = new List<string>();

        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                var full = Path.GetFullPath(path);
                if (Directory.Exists(full) && !roots.Contains(full, StringComparer.OrdinalIgnoreCase))
                    roots.Add(full);
            }
            catch
            {
                // Ignore malformed paths during auto-discovery.
            }
        }

        Add(userSelectedRoot);
        Add(Path.Combine(BaseDirectory, "Models"));
        Add(Path.Combine(BaseDirectory, "paddle-models-onnx"));
        Add(Path.Combine(ProjectRoot, "Models"));
        Add(Path.Combine(ProjectRoot, "paddle-models-onnx"));

        var current = new DirectoryInfo(BaseDirectory);
        for (var level = 0; level < 5 && current is not null; level++, current = current.Parent)
        {
            Add(Path.Combine(current.FullName, "Models"));
            Add(Path.Combine(current.FullName, "paddle-models-onnx"));
        }

        // Classroom development location provided by the user. It is only an auto-discovery fallback;
        // published builds do not depend on this absolute path.
        Add(@"C:\Users\jack\Desktop\jiqixuexi\pdf\paddle-models-onnx");
        Add(@"C:\Users\jack\Desktop\jiqixuexi\pdf");

        return roots;
    }

    private static string EnsureWritableDirectory(string preferred, string fallback)
    {
        try
        {
            Directory.CreateDirectory(preferred);
            var probe = Path.Combine(preferred, $".write-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return preferred;
        }
        catch
        {
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }
}
