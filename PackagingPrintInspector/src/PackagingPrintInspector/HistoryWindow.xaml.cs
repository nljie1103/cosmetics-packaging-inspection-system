using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Services;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector;

public partial class HistoryWindow : Window
{
    private readonly HistoryService _historyService = new();
    private readonly List<HistoryEntry> _entries;
    private HistoryEntry? _current;

    public HistoryWindow()
    {
        InitializeComponent();
        _entries = _historyService.LoadAll().Select(x => new HistoryEntry { Record = x.Record, Directory = x.Directory }).ToList();
        HistoryList.ItemsSource = _entries;
        CountText.Text = $"{_entries.Count} 条";
        if (_entries.Count > 0) HistoryList.SelectedIndex = 0;
    }

    private void HistoryList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is not HistoryEntry entry) return;
        _current = entry;
        var preview = Path.Combine(entry.Directory, entry.Record.PreviewImage);
        if (File.Exists(preview))
        {
            var source = ImageSourceHelper.LoadPreview(preview, 2400);
            HistoryViewer.SetImage(source, entry.Record.SourceWidth, entry.Record.SourceHeight);
            HistoryViewer.SetLocalization(entry.Record.LocalizationQuad);
            HistoryViewer.SetIssues(entry.Record.Comparisons);
        }
        else HistoryViewer.ClearImage();

        ComparisonList.ItemsSource = entry.Record.Comparisons;
        DetailText.Text = $"{entry.Record.TimestampText} · {entry.Record.Result} · {entry.Record.LocalizationMethod} {entry.Record.LocalizationConfidence:P1} · {entry.Record.Summary}";
        OpenSourceButton.IsEnabled = File.Exists(entry.Record.SourceImagePath);
        OpenReportButton.IsEnabled = !string.IsNullOrWhiteSpace(entry.Record.ReportPdf) && File.Exists(entry.Record.ReportPdf);
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => HistoryViewer.ZoomOut();
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => HistoryViewer.ZoomIn();
    private void Fit_Click(object sender, RoutedEventArgs e) => HistoryViewer.FitToView();

    private void OpenSource_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null || !File.Exists(_current.Record.SourceImagePath)) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_current.Record.SourceImagePath}\"") { UseShellExecute = true });
    }

    private void OpenReport_Click(object sender, RoutedEventArgs e)
    {
        if (_current is null || !File.Exists(_current.Record.ReportPdf)) return;
        Process.Start(new ProcessStartInfo(_current.Record.ReportPdf) { UseShellExecute = true });
    }
}
