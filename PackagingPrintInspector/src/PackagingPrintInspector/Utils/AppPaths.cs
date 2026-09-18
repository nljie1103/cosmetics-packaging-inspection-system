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

        // 1. User-selected model folder.
        Add(userSelectedRoot);

        // 2. Published / installed model payload.
        Add(Path.Combine(BaseDirectory, "Models"));
        Add(Path.Combine(BaseDirectory, "paddle-models-onnx"));

        // 3. Local source-tree models for development.
        Add(Path.Combine(ProjectRoot, "Models"));
        Add(Path.Combine(ProjectRoot, "paddle-models-onnx"));

        // 4. Shared course-project model folder discovered structurally.
        //    No drive letter, Windows user name, or fixed folder name is required.
        if (!PathsEqual(ProjectRoot, BaseDirectory))
        {
            var current = new DirectoryInfo(ProjectRoot);
            for (var level = 0; level < 5 && current is not null; level++, current = current.Parent)
            {
                Add(Path.Combine(current.FullName, "Models"));
                Add(Path.Combine(current.FullName, "paddle-models-onnx"));

                try
                {
                    foreach (var child in current.EnumerateDirectories())
                    {
                        if (LooksLikeSharedModelRoot(child.FullName)) Add(child.FullName);
                    }
                }
                catch
                {
                    // Discovery is best-effort.
                }
            }
        }

        return roots;
    }

    private static bool LooksLikeSharedModelRoot(string root)
    {
        try
        {
            // Never mistake an application/source-project folder for a model root.
            if (Directory.EnumerateFiles(root, "*.sln", SearchOption.TopDirectoryOnly).Any()) return false;
            if (Directory.Exists(Path.Combine(root, "src"))) return false;

            var det = false;
            var rec = false;
            foreach (var file in EnumerateFilesToDepth(root, "*.onnx", maxDepth: 3).Take(64))
            {
                var normalized = Path.GetRelativePath(root, file).Replace('\\', '/').ToLowerInvariant();
                if (normalized.Contains("det") && !normalized.Contains("doc_ori") && !normalized.Contains("layout")) det = true;
                if (normalized.Contains("rec") && !normalized.Contains("textline_ori") && !normalized.Contains("layout")) rec = true;
                if (det && rec) return true;
            }
        }
        catch
        {
            // Not a usable model root.
        }

        return false;
    }

    private static IEnumerable<string> EnumerateFilesToDepth(string root, string pattern, int maxDepth)
    {
        var pending = new Queue<(string Path, int Depth)>();
        pending.Enqueue((root, 0));

        while (pending.Count > 0)
        {
            var (path, depth) = pending.Dequeue();
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(path, pattern, SearchOption.TopDirectoryOnly); }
            catch { continue; }
            foreach (var file in files) yield return file;

            if (depth >= maxDepth) continue;
            IEnumerable<string> directories;
            try { directories = Directory.EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly); }
            catch { continue; }
            foreach (var directory in directories) pending.Enqueue((directory, depth + 1));
        }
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
