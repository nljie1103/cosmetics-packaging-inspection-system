using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using PackagingPrintInspector.Models;
using PackagingPrintInspector.Services;
using PackagingPrintInspector.Utils;

namespace PackagingPrintInspector;

public partial class MainWindow : Window
{
    private readonly TemplateLoader _templateLoader = new();
    private readonly LocalizationService _localizationService = new();
    private readonly LineComparisonService _comparisonService = new();
    private readonly HistoryService _historyService = new();
    private readonly PdfReportService _reportService = new();
    private readonly OcrModelResolver _modelResolver = new();
    private readonly UserPreferencesService _preferences = new();

    private LoadedTemplate? _template;
    private string? _sourceImagePath;
    private PaddleOcrService? _ocrService;
    private string? _preferredModelRoot;
    private LocalizationResult? _currentLocalization;
    private InspectionRecord? _currentRecord;
    private string? _currentHistoryDirectory;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeOcrAsync();
        Closed += (_, _) => _ocrService?.Dispose();
    }

    private async Task InitializeOcrAsync()
    {
        try
        {
            ModelBadgeText.Text = "正在加载 PP-OCRv6...";
            ModelDot.Fill = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            var bundle = await Task.Run(() => _modelResolver.Resolve(_preferredModelRoot));
            if (bundle is null)
            {
                _ocrService?.Dispose();
                _ocrService = null;
                ModelBadgeText.Text = "PP-OCRv6 未找到";
                ModelDot.Fill = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                StatusText.Text = "未找到完整的 Det + Rec 模型，请点击右上角“模型目录”。";
            }
            else
            {
                var newService = await Task.Run(() => new PaddleOcrService(bundle));
                _ocrService?.Dispose();
                _ocrService = newService;
                ModelBadgeText.Text = $"PP-OCRv6 Ready · {Path.GetFileName(Path.GetDirectoryName(bundle.DetectionModelPath))}";
                ModelDot.Fill = new SolidColorBrush(Color.FromRgb(22, 163, 74));
                StatusText.Text = "PP-OCRv6 模型已就绪。";
            }
        }
        catch (Exception ex)
        {
            _ocrService?.Dispose();
            _ocrService = null;
            ModelBadgeText.Text = "模型加载失败";
            ModelDot.Fill = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            StatusText.Text = ex.Message;
            AppLogger.Error("OCR model initialization failed.", ex);
        }
        finally
        {
            UpdateActionState();
        }
    }

    private void SelectTemplate_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择模板包中的 result.json（同目录需包含 roi.png）",
            Filter = "模板结果 (result.json)|result.json|JSON 文件 (*.json)|*.json",
            Multiselect = false,
            InitialDirectory = _preferences.LastTemplateDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialog.ShowDialog(this) == true) LoadTemplate(dialog.FileName);
    }

    private void LoadTemplate(string jsonPath)
    {
        try
        {
            _template = _templateLoader.LoadFromJson(jsonPath);
            _preferences.RememberTemplateFile(jsonPath);
            TemplatePathText.Text = _template.Directory;
            ResultSubtitle.Text = $"模板包已载入 · {_template.VisualLinesForComparison.Count} 行固定文字 + {_template.LogicalFieldExpectations.Count} 个逻辑字段 + {_template.ReferenceExpectations.Count} 项参考值";
            ResetDetectionResult();
            StatusText.Text = $"模板包已载入：{_template.DisplayName} · 固定文字 {_template.VisualLinesForComparison.Count} 行 · 逻辑字段 {_template.LogicalFieldExpectations.Count} 个 · 参考值 {_template.ReferenceExpectations.Count} 项 · 已读取视觉定位图";
            UpdateActionState();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Template loading failed.", ex);
            MessageBox.Show(this, ex.Message, "模板读取失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SelectImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择实拍包装图像",
            Filter = "图像文件|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件|*.*",
            Multiselect = false,
            InitialDirectory = _preferences.LastImageDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (dialog.ShowDialog(this) == true) LoadSourceImage(dialog.FileName);
    }

    private void LoadSourceImage(string path)
    {
        try
        {
            if (!File.Exists(path)) throw new FileNotFoundException("图像不存在。", path);
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".bmp" or ".png" or ".jpg" or ".jpeg" or ".tif" or ".tiff"))
                throw new InvalidDataException("请选择 BMP / PNG / JPG / TIFF 图像。");

            var size = ImageSourceHelper.GetPixelSize(path);
            var preview = ImageSourceHelper.LoadPreview(path, 2400);
            ImageViewer.SetImage(preview, size.Width, size.Height);
            _sourceImagePath = Path.GetFullPath(path);
            _preferences.RememberImageFile(_sourceImagePath);
            ImagePathText.Text = _sourceImagePath;
            EmptyState.Visibility = Visibility.Collapsed;
            ResetDetectionResult();
            StatusText.Text = $"实拍图已载入：{Path.GetFileName(path)} · {size.Width}×{size.Height}";
            UpdateActionState();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Source image loading failed.", ex);
            MessageBox.Show(this, ex.Message, "图像读取失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Detect_Click(object sender, RoutedEventArgs e)
    {
        if (_template is null || string.IsNullOrWhiteSpace(_sourceImagePath) || _ocrService is null || _busy) return;
        var sw = Stopwatch.StartNew();
        var sourcePath = _sourceImagePath;
        AppLogger.Info($"Inspection start. template='{_template.JsonPath}', roi='{_template.RoiImagePath}', source='{sourcePath}', workingSet={Environment.WorkingSet / 1024 / 1024} MB");
        SetBusy(true, "步骤 1/4 · 正在定位印刷模板...");
        try
        {
            _currentLocalization = await _localizationService.LocateAsync(_template.RoiImagePath, sourcePath);
            AppLogger.Info($"Inspection localization returned. success={_currentLocalization.Success}, workingSet={Environment.WorkingSet / 1024 / 1024} MB");
            if (!_currentLocalization.Success || _currentLocalization.AlignedPngBytes is not { Length: > 0 })
            {
                sw.Stop();
                await SaveLocalizationFailureAsync(sw.Elapsed);
                ShowNg("模板定位失败", _currentLocalization.Message);
                return;
            }

            ImageViewer.SetLocalization(_currentLocalization.SourceQuad);
            LocalizationText.Text = $"{_currentLocalization.Method} · {_currentLocalization.Confidence:P1}";
            SetBusy(true, "步骤 2/4 · 定位完成，正在运行 PP-OCRv6...");

            var aligned = new RenderedImage
            {
                PngBytes = _currentLocalization.AlignedPngBytes,
                PixelWidth = _currentLocalization.AlignedWidth,
                PixelHeight = _currentLocalization.AlignedHeight
            };
            var ocr = await _ocrService.RecognizeAsync(aligned);
            AppLogger.Info($"Inspection OCR returned. lines={ocr.Lines.Count}, image={ocr.ImageWidth}x{ocr.ImageHeight}, workingSet={Environment.WorkingSet / 1024 / 1024} MB");
            if (ocr.Lines.Count == 0)
                throw new InvalidOperationException("定位区域内没有识别到文字。请检查模板定位是否正确、实拍图是否清晰。 ");

            SetBusy(true, "步骤 3/4 · 正在逐行比对标准文字...");
            var templateSize = ImageSourceHelper.GetPixelSize(_template.RoiImagePath);
            var comparisons = _comparisonService.Compare(
                _template.VisualLinesForComparison, _template.LogicalFieldExpectations, _template.ReferenceExpectations,
                templateSize.Width, templateSize.Height,
                ocr.Lines, ocr.ImageWidth, ocr.ImageHeight,
                _currentLocalization);

            sw.Stop();
            var required = comparisons.Where(x => x.TemplateText != "（模板无此文字）").ToList();
            var matched = required.Count(x => x.IsMatch);
            var overallOk = comparisons.Count > 0 && comparisons.All(x => x.IsMatch);
            var requiredCount = _template.RequiredComparisonCount;

            _currentRecord = new InspectionRecord
            {
                Timestamp = DateTime.Now,
                TemplateDirectory = _template.Directory,
                TemplateName = _template.DisplayName,
                SourceImagePath = sourcePath,
                SourceImageName = Path.GetFileName(sourcePath),
                Result = overallOk ? "OK" : "NG",
                LocalizationMethod = _currentLocalization.Method,
                LocalizationConfidence = _currentLocalization.Confidence,
                ElapsedSeconds = sw.Elapsed.TotalSeconds,
                TemplateLineCount = requiredCount,
                MatchedLineCount = matched,
                SourceWidth = _currentLocalization.SourceWidth,
                SourceHeight = _currentLocalization.SourceHeight,
                LocalizationQuad = _currentLocalization.SourceQuad.Select(p => p.ToArray()).ToList(),
                Comparisons = comparisons
            };

            SetBusy(true, "步骤 4/4 · 正在保存检测历史...");
            _currentHistoryDirectory = await _historyService.SaveAsync(_currentRecord, _currentLocalization);
            AppLogger.Info($"Inspection history saved. dir='{_currentHistoryDirectory}', workingSet={Environment.WorkingSet / 1024 / 1024} MB");

            ComparisonList.ItemsSource = comparisons;
            LineCountText.Text = $"{comparisons.Count} 项";
            MatchSummaryText.Text = $"{matched}/{requiredCount} 通过";
            ImageViewer.SetIssues(comparisons);
            ReportButton.IsEnabled = true;

            if (overallOk)
                ShowOk($"全部 {requiredCount} 项标准内容通过比对", $"检测耗时 {sw.Elapsed.TotalSeconds:F2} s");
            else
            {
                var failed = comparisons.Count(x => !x.IsMatch);
                ShowNg($"发现 {failed} 项差异", $"{matched}/{requiredCount} 项标准内容通过 · {sw.Elapsed.TotalSeconds:F2} s");
                var firstFail = comparisons.FirstOrDefault(x => !x.IsMatch);
                if (firstFail is not null) ComparisonList.SelectedItem = firstFail;
            }

            StatusText.Text = $"检测完成 · 历史记录已保存到 {_currentHistoryDirectory}";
            AppLogger.Info($"Inspection complete. result={_currentRecord.Result}, elapsed={sw.Elapsed.TotalSeconds:F2}s");
        }
        catch (Exception ex)
        {
            sw.Stop();
            AppLogger.Error("Inspection failed.", ex);
            ShowNg("检测失败", ex.Message);
            MessageBox.Show(this,
                $"检测没有完成。\n\n{ex.Message}\n\n已记录日志：{AppPaths.LogsDirectory}",
                "检测失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async Task SaveLocalizationFailureAsync(TimeSpan elapsed)
    {
        if (_template is null || _sourceImagePath is null || _currentLocalization is null) return;
        _currentRecord = new InspectionRecord
        {
            Timestamp = DateTime.Now,
            TemplateDirectory = _template.Directory,
            TemplateName = _template.DisplayName,
            SourceImagePath = _sourceImagePath,
            SourceImageName = Path.GetFileName(_sourceImagePath),
            Result = "NG",
            LocalizationMethod = string.IsNullOrWhiteSpace(_currentLocalization.Method) ? "定位失败" : _currentLocalization.Method,
            LocalizationConfidence = _currentLocalization.Confidence,
            ElapsedSeconds = elapsed.TotalSeconds,
            TemplateLineCount = _template.RequiredComparisonCount,
            MatchedLineCount = 0,
            SourceWidth = _currentLocalization.SourceWidth,
            SourceHeight = _currentLocalization.SourceHeight,
            LocalizationQuad = _currentLocalization.SourceQuad.Select(p => p.ToArray()).ToList(),
            Comparisons = []
        };
        _currentHistoryDirectory = await _historyService.SaveAsync(_currentRecord, _currentLocalization);
        ReportButton.IsEnabled = true;
    }

    private void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        if (_currentRecord is null || string.IsNullOrWhiteSpace(_currentHistoryDirectory)) return;
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "导出 PDF 检测报告",
                Filter = "PDF 报告 (*.pdf)|*.pdf",
                FileName = $"Inspection_{_currentRecord.Timestamp:yyyyMMdd_HHmmss}_{Path.GetFileNameWithoutExtension(_currentRecord.SourceImageName)}_{_currentRecord.Result}.pdf",
                InitialDirectory = AppPaths.ReportsDirectory
            };
            if (dialog.ShowDialog(this) != true) return;
            var annotatedSource = Path.Combine(_currentHistoryDirectory, _currentRecord.AnnotatedSourceImage);
            var annotatedAligned = Path.Combine(_currentHistoryDirectory, _currentRecord.AnnotatedAlignedImage);
            var sourceFallback = Path.Combine(_currentHistoryDirectory, _currentRecord.PreviewImage);
            var alignedFallback = Path.Combine(_currentHistoryDirectory, _currentRecord.AlignedImage);
            var path = _reportService.Generate(
                _currentRecord,
                File.Exists(annotatedSource) ? annotatedSource : (File.Exists(sourceFallback) ? sourceFallback : null),
                File.Exists(annotatedAligned) ? annotatedAligned : (File.Exists(alignedFallback) ? alignedFallback : null),
                dialog.FileName);
            _currentRecord.ReportPdf = path;
            _historyService.UpdateRecord(_currentRecord, _currentHistoryDirectory);
            StatusText.Text = $"PDF 报告已导出：{path}";
            if (MessageBox.Show(this, "PDF 检测报告已生成。\n\n是否立即打开？", "报告完成", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLogger.Error("PDF report export failed.", ex);
            MessageBox.Show(this, ex.Message, "报告导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        var window = new HistoryWindow { Owner = this };
        window.ShowDialog();
    }

    private async void ModelFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 PP-OCRv6 模型目录中的任意 ONNX 文件",
            Filter = "ONNX 模型 (*.onnx)|*.onnx",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        var dir = Path.GetDirectoryName(dialog.FileName)!;
        _preferredModelRoot = Directory.GetParent(dir)?.FullName ?? dir;
        await InitializeOcrAsync();
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ImageViewer.ZoomOut();
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ImageViewer.ZoomIn();
    private void Fit_Click(object sender, RoutedEventArgs e) => ImageViewer.FitToView();

    private void ComparisonList_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ComparisonList.SelectedItem is LineComparison comparison && !comparison.IsMatch)
            ImageViewer.SetIssues([comparison]);
        else if (_currentRecord is not null)
            ImageViewer.SetIssues(_currentRecord.Comparisons);
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            DropOverlay.Visibility = Visibility.Visible;
        }
        else e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[]?)e.Data.GetData(DataFormats.FileDrop) ?? [];
        foreach (var path in files)
        {
            if (Directory.Exists(path))
            {
                var json = Path.Combine(path, "result.json");
                if (File.Exists(json)) LoadTemplate(json);
                continue;
            }
            if (Path.GetFileName(path).Equals("result.json", StringComparison.OrdinalIgnoreCase)) LoadTemplate(path);
            else if (Path.GetExtension(path).ToLowerInvariant() is ".bmp" or ".png" or ".jpg" or ".jpeg" or ".tif" or ".tiff") LoadSourceImage(path);
        }
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        base.OnDragLeave(e);
    }

    private void SetBusy(bool busy, string? message)
    {
        _busy = busy;
        BusyProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(message))
        {
            StatusText.Text = message;
            StatusRightText.Text = "处理中...";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(8, 145, 178));
        }
        else
        {
            StatusRightText.Text = "Ready";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(22, 163, 74));
        }
        UpdateActionState();
    }

    private void UpdateActionState()
    {
        DetectButton.IsEnabled = !_busy && _template is not null && !string.IsNullOrWhiteSpace(_sourceImagePath) && _ocrService is not null;
        ReportButton.IsEnabled = !_busy && _currentRecord is not null && !string.IsNullOrWhiteSpace(_currentHistoryDirectory);
    }

    private void ResetDetectionResult()
    {
        _currentLocalization = null;
        _currentRecord = null;
        _currentHistoryDirectory = null;
        ComparisonList.ItemsSource = null;
        ImageViewer.ClearOverlays();
        ResultText.Text = "WAIT";
        ResultText.Foreground = (Brush)FindResource("MutedForegroundBrush");
        ResultBadge.Background = (Brush)FindResource("SubtleBrush");
        LocalizationText.Text = "—";
        MatchSummaryText.Text = "—";
        LineCountText.Text = "0 项";
        ReportButton.IsEnabled = false;
    }

    private void ShowOk(string title, string detail)
    {
        ResultText.Text = "OK";
        ResultText.Foreground = (Brush)FindResource("SuccessBrush");
        ResultBadge.Background = (Brush)FindResource("SuccessSoftBrush");
        ResultSubtitle.Text = $"{title} · {detail}";
        StatusRightText.Text = "OK";
        StatusDot.Fill = new SolidColorBrush(Color.FromRgb(22, 163, 74));
    }

    private void ShowNg(string title, string detail)
    {
        ResultText.Text = "NG";
        ResultText.Foreground = (Brush)FindResource("DangerBrush");
        ResultBadge.Background = (Brush)FindResource("DangerSoftBrush");
        ResultSubtitle.Text = $"{title} · {detail}";
        StatusRightText.Text = "NG";
        StatusDot.Fill = new SolidColorBrush(Color.FromRgb(220, 38, 38));
    }
}
