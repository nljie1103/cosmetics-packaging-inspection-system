namespace PackagingPrintInspector.Utils;

public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string ProjectRoot
    {
        get
        {
            var dir = new DirectoryInfo(BaseDirectory);
            for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
            {
                try
                {
                    if (dir.GetFiles("PackagingPrintInspector.sln", SearchOption.TopDirectoryOnly).Length > 0)
                        return dir.FullName;
                }
                catch
                {
                    // Keep walking upward. Installed builds normally return BaseDirectory.
                }
            }

            return BaseDirectory;
        }
    }

    public static bool IsDevelopmentTree => !PathsEqual(ProjectRoot, BaseDirectory);

    public static string UserDataDirectory => EnsureDirectory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PackagingPrintInspector"));

    public static string PreferencesFile => Path.Combine(UserDataDirectory, "preferences.json");
    public static string LogsDirectory => IsDevelopmentTree
        ? EnsureWritableDirectory(Path.Combine(ProjectRoot, "logs"), Path.Combine(UserDataDirectory, "logs"))
        : EnsureDirectory(Path.Combine(UserDataDirectory, "logs"));

    public static string UserDocumentsDirectory => EnsureDirectory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "PackagingPrintInspector"));

    public static string HistoryDirectory => IsDevelopmentTree
        ? EnsureWritableDirectory(Path.Combine(ProjectRoot, "history"), Path.Combine(UserDocumentsDirectory, "history"))
        : EnsureDirectory(Path.Combine(UserDocumentsDirectory, "history"));

    public static string ReportsDirectory => IsDevelopmentTree
        ? EnsureWritableDirectory(Path.Combine(ProjectRoot, "reports"), Path.Combine(UserDocumentsDirectory, "reports"))
        : EnsureDirectory(Path.Combine(UserDocumentsDirectory, "reports"));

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
                // Ignore malformed or inaccessible optional paths.
            }
        }

        // 1. A folder explicitly chosen by the user always wins.
        Add(userSelectedRoot);

        // 2. Published / installed builds carry a normalized model payload beside the EXE.
        Add(Path.Combine(BaseDirectory, "Models"));
        Add(Path.Combine(BaseDirectory, "paddle-models-onnx"));

        // 3. Development/source tree candidates.
        Add(Path.Combine(ProjectRoot, "Models"));
        Add(Path.Combine(ProjectRoot, "paddle-models-onnx"));
        Add(Path.Combine(ProjectRoot, "模型"));

        // 4. Clean workspace layout: walk upward and inspect only known model-folder names.
        //    Never classify arbitrary sibling/source folders as model roots.
        if (!PathsEqual(ProjectRoot, BaseDirectory))
        {
            var current = new DirectoryInfo(ProjectRoot);
            for (var level = 0; level < 8 && current is not null; level++, current = current.Parent)
            {
                Add(Path.Combine(current.FullName, "模型"));
                Add(Path.Combine(current.FullName, "Models"));
                Add(Path.Combine(current.FullName, "paddle-models-onnx"));
            }
        }

        return roots;
    }

    private static bool PathsEqual(string left, string right)
    {
        try
        {
            return string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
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
            return EnsureDirectory(fallback);
        }
    }

    private static string EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }
}
