namespace PackagingPrintInspector.Models;

public sealed class ModelBundle
{
    public string RootDirectory { get; init; } = string.Empty;
    public string DetectionModelPath { get; init; } = string.Empty;
    public string RecognitionModelPath { get; init; } = string.Empty;
    public string? DictionaryPath { get; init; }
    public string? RecognitionConfigPath { get; init; }
    public string? DetectionConfigPath { get; init; }
    public IReadOnlyList<string>? EmbeddedCharacterDictionary { get; init; }

    public bool IsComplete => File.Exists(DetectionModelPath)
                              && File.Exists(RecognitionModelPath)
                              && ((EmbeddedCharacterDictionary?.Count ?? 0) > 0 || (DictionaryPath is not null && File.Exists(DictionaryPath)));
}
