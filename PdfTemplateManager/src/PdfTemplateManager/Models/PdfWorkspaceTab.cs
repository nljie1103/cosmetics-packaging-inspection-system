using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PdfTemplateManager.Models;

public sealed class PdfWorkspaceTab : INotifyPropertyChanged
{
    private int _pageIndex;
    private SelectionRegion? _selection;
    private OcrResult? _ocrResult;
    private int _dpi = 600;
    private double _zoom = 1.0;
    private bool _templateSaved;

    public required PdfDocumentInfo Document { get; init; }
    public Guid Id { get; } = Guid.NewGuid();
    public string FullPath => Document.Path;
    public string DisplayName => Path.GetFileName(Document.Path);
    public string ShortName
    {
        get
        {
            var name = Path.GetFileNameWithoutExtension(Document.Path);
            return name.Length <= 28 ? name : name[..25] + "…";
        }
    }

    public int PageIndex
    {
        get => _pageIndex;
        set => SetField(ref _pageIndex, value);
    }

    public SelectionRegion? Selection
    {
        get => _selection;
        set => SetField(ref _selection, value);
    }

    public OcrResult? OcrResult
    {
        get => _ocrResult;
        set
        {
            if (SetField(ref _ocrResult, value))
                OnPropertyChanged(nameof(HasOcrResult));
        }
    }

    public bool HasOcrResult => OcrResult is { Lines.Count: > 0 };

    public int Dpi
    {
        get => _dpi;
        set => SetField(ref _dpi, value);
    }

    public double Zoom
    {
        get => _zoom;
        set => SetField(ref _zoom, value);
    }

    public bool HasViewState { get; set; }

    public bool TemplateSaved
    {
        get => _templateSaved;
        set => SetField(ref _templateSaved, value);
    }

    public RenderedImage? CachedRoiImage { get; set; }
    public SelectionRegion? CachedSelection { get; set; }
    public int CachedDpi { get; set; }
    public int CachedPageIndex { get; set; } = -1;

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
