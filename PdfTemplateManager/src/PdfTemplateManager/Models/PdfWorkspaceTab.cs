using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PdfTemplateManager.Models;

public sealed class PdfWorkspaceTab : INotifyPropertyChanged
{
    private int _pageIndex;
    private OcrResult? _ocrResult;
    private int _dpi = 600;
    private double _zoom = 1.0;
    private bool _templateSaved;
    private bool _isBusy;
    private string _busyMessage = string.Empty;
    private bool _hasBackgroundError;
    private string _backgroundErrorMessage = string.Empty;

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

    public List<SelectionRegion> Selections { get; set; } = [];
    public List<LogicalField> LogicalFields { get; set; } = [];

    // Backward-compatible convenience property: region 1 is the visual template.
    public SelectionRegion? Selection
    {
        get => Selections.FirstOrDefault();
        set
        {
            Selections = value is null ? [] : [value];
            OnPropertyChanged();
            OnPropertyChanged(nameof(Selections));
        }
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

    public bool IsBusy
    {
        get => _isBusy;
        set => SetField(ref _isBusy, value);
    }

    public string BusyMessage
    {
        get => _busyMessage;
        set => SetField(ref _busyMessage, value ?? string.Empty);
    }

    public bool HasBackgroundError
    {
        get => _hasBackgroundError;
        set => SetField(ref _hasBackgroundError, value);
    }

    public string BackgroundErrorMessage
    {
        get => _backgroundErrorMessage;
        set => SetField(ref _backgroundErrorMessage, value ?? string.Empty);
    }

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
