namespace PackagingPrintInspector.Utils;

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
                    if (dir.GetFiles("PackagingPrintInspector.sln", SearchOption.TopDirectoryOnly).Length > 0)
                        return dir.FullName;
                }
                catch { }
            }
            return BaseDirectory;
        }
    }

    public static string LogsDirectory => EnsureWritableDirectory(
        Path.Combine(ProjectRoot, "logs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PackagingPrintInspector", "logs"));

    public static string HistoryDirectory => EnsureWritableDirectory(
        Path.Combine(ProjectRoot, "history"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PackagingPrintInspector", "history"));

    public static string ReportsDirectory => EnsureWritableDirectory(
        Path.Combine(ProjectRoot, "reports"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PackagingPrintInspector", "reports"));

    public static string PreferencesDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PackagingPrintInspector");

    public static string PreferencesFile => Path.Combine(PreferencesDirectory, "preferences.json");

    public static IEnumerable<string> GetCandidateModelRoots(string? userSelectedRoot = null)
    {
        var roots = new List<string>();
        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                var full = Path.GetFullPath(path);
                if (Directory.Exists(full) && !roots.Contains(full, StringComparer.OrdinalIgnoreCase)) roots.Add(full);
            }
            catch { }
        }

        Add(userSelectedRoot);
        Add(Path.Combine(BaseDirectory, "Models"));
        Add(Path.Combine(BaseDirectory, "paddle-models-onnx"));
        Add(Path.Combine(ProjectRoot, "Models"));
        Add(Path.Combine(ProjectRoot, "paddle-models-onnx"));
        var current = new DirectoryInfo(BaseDirectory);
        for (var i = 0; i < 5 && current is not null; i++, current = current.Parent)
        {
            Add(Path.Combine(current.FullName, "Models"));
            Add(Path.Combine(current.FullName, "paddle-models-onnx"));
        }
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
