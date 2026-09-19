using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PackagingPrintInspector.Models;

public sealed class InspectionWorkspaceTab : INotifyPropertyChanged
{
    private LoadedTemplate? _template;
    private string? _sourceImagePath;
    private LocalizationResult? _localization;
    private InspectionRecord? _record;
    private string? _historyDirectory;
    private bool _isBusy;
    private string _busyMessage = string.Empty;
    private bool _hasBackgroundError;
    private string _backgroundErrorMessage = string.Empty;

    public Guid Id { get; } = Guid.NewGuid();

    public LoadedTemplate? Template
    {
        get => _template;
        set
        {
            if (ReferenceEquals(_template, value)) return;
            _template = value;
            NotifyTabIdentityChanged();
        }
    }

    public string? SourceImagePath
    {
        get => _sourceImagePath;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : Path.GetFullPath(value);
            if (string.Equals(_sourceImagePath, normalized, StringComparison.OrdinalIgnoreCase)) return;
            _sourceImagePath = normalized;
            NotifyTabIdentityChanged();
        }
    }

    public LocalizationResult? Localization
    {
        get => _localization;
        set => SetField(ref _localization, value);
    }

    public InspectionRecord? Record
    {
        get => _record;
        set
        {
            if (SetField(ref _record, value))
            {
                OnPropertyChanged(nameof(Result));
                OnPropertyChanged(nameof(HasResult));
            }
        }
    }

    public string? HistoryDirectory
    {
        get => _historyDirectory;
        set => SetField(ref _historyDirectory, value);
    }

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SourceImagePath))
                return Path.GetFileName(SourceImagePath);
            if (Template is not null)
                return $"{Template.DisplayName} · 待选实拍图";
            return "新检测";
        }
    }

    public string FullDisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SourceImagePath))
                return Path.GetFileName(SourceImagePath);
            if (Template is not null)
                return Template.DisplayName;
            return "新检测";
        }
    }

    public string ShortName
    {
        get
        {
            var name = DisplayName;
            if (name.Length <= 30) return name;
            return name[..27] + "…";
        }
    }

    public string Result => Record?.Result ?? string.Empty;
    public bool HasResult => Record is not null;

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

    private void NotifyTabIdentityChanged()
    {
        OnPropertyChanged(nameof(Template));
        OnPropertyChanged(nameof(SourceImagePath));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(FullDisplayName));
        OnPropertyChanged(nameof(ShortName));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
