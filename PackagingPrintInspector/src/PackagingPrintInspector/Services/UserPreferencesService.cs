using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector.Services;

public sealed class UserPreferencesService
{
    private readonly object _sync = new();
    private UserPreferences _preferences;

    public UserPreferencesService()
    {
        _preferences = Load();
    }

    public string? LastTemplateDirectory => GetExistingDirectory(_preferences.LastTemplateDirectory);
    public string? LastImageDirectory => GetExistingDirectory(_preferences.LastImageDirectory);
    public string? PreferredModelRoot => GetExistingDirectory(_preferences.PreferredModelRoot);

    public void RememberTemplateFile(string? filePath)
    {
        var directory = GetParentDirectory(filePath);
        if (directory is null) return;
        lock (_sync)
        {
            _preferences.LastTemplateDirectory = directory;
            SaveUnsafe();
        }
    }

    public void RememberImageFile(string? filePath)
    {
        var directory = GetParentDirectory(filePath);
        if (directory is null) return;
        lock (_sync)
        {
            _preferences.LastImageDirectory = directory;
            SaveUnsafe();
        }
    }


    public void RememberModelRoot(string? directory)
    {
        var existing = GetExistingDirectory(directory);
        if (existing is null) return;
        lock (_sync)
        {
            _preferences.PreferredModelRoot = existing;
            SaveUnsafe();
        }
    }

    private static string? GetParentDirectory(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        try
        {
            var fullPath = Path.GetFullPath(filePath);
            var directory = Path.GetDirectoryName(fullPath);
            return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory) ? directory : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? GetExistingDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        try { return Directory.Exists(directory) ? directory : null; }
        catch { return null; }
    }

    private static UserPreferences Load()
    {
        try
        {
            if (!File.Exists(AppPaths.PreferencesFile)) return new UserPreferences();
            var json = File.ReadAllText(AppPaths.PreferencesFile, Encoding.UTF8);
            return JsonSerializer.Deserialize<UserPreferences>(json) ?? new UserPreferences();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load user preferences.", ex);
            return new UserPreferences();
        }
    }

    private void SaveUnsafe()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.PreferencesFile)!);
            var json = JsonSerializer.Serialize(_preferences, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(AppPaths.PreferencesFile, json, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to save user preferences.", ex);
        }
    }

    private sealed class UserPreferences
    {
        public string? LastTemplateDirectory { get; set; }
        public string? LastImageDirectory { get; set; }
        public string? PreferredModelRoot { get; set; }
    }
}
