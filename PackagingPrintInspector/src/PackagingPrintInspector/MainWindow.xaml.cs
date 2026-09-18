using System.Collections.ObjectModel;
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

    private readonly ObservableCollection<InspectionWorkspaceTab> _tabs = [];
    private InspectionWorkspaceTab? _activeTab;
    private bool _suppressTabSelectionEvent;

    public MainWindow()
    {
        InitializeComponent();
        InspectionTabs.ItemsSource = _tabs;
        _suppressTabSelectionEvent = true;
        var firstTab = new InspectionWorkspaceTab();
        _tabs.Add(firstTab);
        _activeTab = firstTab;
        InspectionTabs.SelectedItem = firstTab;
        _suppressTabSelectionEvent = false;
        UpdateInspectionTabCount();
        _preferredModelRoot = _preferences.PreferredModelRoot;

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
                ModelBadge.ToolTip = $"模型根目录：{bundle.RootDirectory}\nDet：{bundle.DetectionModelPath}\nRec：{bundle.RecognitionModelPath}";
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
            if (_activeTab is not null) _activeTab.Template = _template;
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
            Title = "选择一个或多个实拍包装图像",
            Filter = "图像文件|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件|*.*",
            Multiselect = true,
            InitialDirectory = _preferences.LastImageDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (dialog.ShowDialog(this) == true)
            OpenImagesInTabs(dialog.FileNames);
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
            if (_activeTab is not null) _activeTab.SourceImagePath = _sourceImagePath;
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
            SyncActiveTabState();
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
        SyncActiveTabState();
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
        var dialog = new OpenFolderDialog
        {
            Title = "选择同时包含 PP-OCRv6 Det + Rec 的模型根目录",
            Multiselect = false,
            FolderName = _preferences.PreferredModelRoot ?? string.Empty
        };
        if (dialog.ShowDialog(this) != true) return;

        _preferredModelRoot = dialog.FolderName;
        await InitializeOcrAsync();
        if (_ocrService is not null)
            _preferences.RememberModelRoot(_preferredModelRoot);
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

    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
        => UpdateDragFeedback(e);

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
        => UpdateDragFeedback(e);

    private void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;
    }

    private void UpdateDragFeedback(DragEventArgs e)
    {
        var paths = TryGetDroppedPaths(e.Data);
        var accepted = paths.Any(IsSupportedDropPath);
        e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        DropOverlay.Visibility = accepted ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;
        try
        {
            var dropped = TryGetDroppedPaths(e.Data);
            if (dropped.Count == 0)
            {
                StatusText.Text = "没有收到可用的拖拽文件。";
                return;
            }

            var templatePaths = new List<string>();
            var imagePaths = new List<string>();
            foreach (var path in dropped)
                ExpandDroppedPath(path, templatePaths, imagePaths);

            templatePaths = templatePaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            imagePaths = imagePaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            LoadedTemplate? droppedTemplate = null;
            if (templatePaths.Count > 0)
            {
                droppedTemplate = _templateLoader.LoadFromJson(templatePaths[0]);
                _preferences.RememberTemplateFile(templatePaths[0]);
            }

            if (imagePaths.Count > 0)
            {
                OpenImagesInTabs(imagePaths, droppedTemplate);
                StatusText.Text = droppedTemplate is null
                    ? $"已拖入 {imagePaths.Count} 张实拍图，每张图对应一个独立检测标签。"
                    : $"已拖入模板和 {imagePaths.Count} 张实拍图，模板已应用到这些检测标签。";
            }
            else if (droppedTemplate is not null)
            {
                ApplyTemplateToActiveTab(droppedTemplate);
                StatusText.Text = $"模板包已拖入当前检测任务：{droppedTemplate.DisplayName}";
            }
            else
            {
                StatusText.Text = "拖入内容中没有找到 result.json 或支持的图像文件。";
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Drag/drop import failed.", ex);
            MessageBox.Show(this, ex.Message, "拖入失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static List<string> TryGetDroppedPaths(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop)) return [];
        return ((string[]?)data.GetData(DataFormats.FileDrop) ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
    }

    private static bool IsSupportedDropPath(string path)
    {
        if (Directory.Exists(path)) return true;
        if (!File.Exists(path)) return false;
        if (Path.GetFileName(path).Equals("result.json", StringComparison.OrdinalIgnoreCase)) return true;
        return IsSupportedImage(path);
    }

    private static bool IsSupportedImage(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".bmp" or ".png" or ".jpg" or ".jpeg" or ".tif" or ".tiff";

    private static void ExpandDroppedPath(string path, List<string> templates, List<string> images)
    {
        if (Directory.Exists(path))
        {
            var json = Path.Combine(path, "result.json");
            if (File.Exists(json))
            {
                // A template package contains roi.png/region images; those are not source photos.
                templates.Add(json);
                return;
            }
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly))
                    if (IsSupportedImage(file)) images.Add(file);
            }
            catch
            {
                // Ignore unreadable entries; valid files already collected remain usable.
            }
            return;
        }

        if (!File.Exists(path)) return;
        if (Path.GetFileName(path).Equals("result.json", StringComparison.OrdinalIgnoreCase)) templates.Add(path);
        else if (IsSupportedImage(path)) images.Add(path);
    }

    private void NewInspectionTab_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var tab = new InspectionWorkspaceTab();
        _tabs.Add(tab);
        SelectInspectionTab(tab);
        UpdateInspectionTabCount();
    }

    private void CloseInspectionTab_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not FrameworkElement { Tag: InspectionWorkspaceTab tab }) return;
        var index = _tabs.IndexOf(tab);
        var wasActive = ReferenceEquals(tab, _activeTab);
        _tabs.Remove(tab);
        if (_tabs.Count == 0) _tabs.Add(new InspectionWorkspaceTab());

        if (wasActive)
        {
            var nextIndex = Math.Clamp(index, 0, _tabs.Count - 1);
            SelectInspectionTab(_tabs[nextIndex]);
        }
        UpdateInspectionTabCount();
        e.Handled = true;
    }

    private void InspectionTabs_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressTabSelectionEvent || _busy) return;
        if (InspectionTabs.SelectedItem is InspectionWorkspaceTab tab && !ReferenceEquals(tab, _activeTab))
            ActivateInspectionTab(tab);
    }

    private void SelectInspectionTab(InspectionWorkspaceTab tab)
    {
        _suppressTabSelectionEvent = true;
        InspectionTabs.SelectedItem = tab;
        _suppressTabSelectionEvent = false;
        ActivateInspectionTab(tab);
    }

    private void ActivateInspectionTab(InspectionWorkspaceTab tab)
    {
        if (!ReferenceEquals(tab, _activeTab))
            SyncActiveTabState();
        _activeTab = tab;
        _template = tab.Template;
        _sourceImagePath = tab.SourceImagePath;
        _currentLocalization = tab.Localization;
        _currentRecord = tab.Record;
        _currentHistoryDirectory = tab.HistoryDirectory;

        TemplatePathText.Text = _template?.Directory ?? "未选择";
        ImagePathText.Text = _sourceImagePath ?? "未选择";

        try
        {
            if (!string.IsNullOrWhiteSpace(_sourceImagePath) && File.Exists(_sourceImagePath))
            {
                var size = ImageSourceHelper.GetPixelSize(_sourceImagePath);
                var preview = ImageSourceHelper.LoadPreview(_sourceImagePath, 2400);
                ImageViewer.SetImage(preview, size.Width, size.Height);
                EmptyState.Visibility = Visibility.Collapsed;
            }
            else
            {
                ImageViewer.ClearImage();
                EmptyState.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to restore inspection tab image.", ex);
            ImageViewer.ClearImage();
            EmptyState.Visibility = Visibility.Visible;
        }

        RenderActiveTabResult();
        UpdateActionState();
        StatusText.Text = $"已切换检测任务：{tab.FullDisplayName}";
    }

    private void RenderActiveTabResult()
    {
        ResetDetectionResult(false);
        _currentLocalization = _activeTab?.Localization;
        _currentRecord = _activeTab?.Record;
        _currentHistoryDirectory = _activeTab?.HistoryDirectory;

        if (_template is not null)
            ResultSubtitle.Text = $"模板包已载入 · {_template.VisualLinesForComparison.Count} 行固定文字 + {_template.LogicalFieldExpectations.Count} 个逻辑字段 + {_template.ReferenceExpectations.Count} 项参考值";
        else
            ResultSubtitle.Text = "等待检测";

        if (_currentLocalization is not null)
        {
            ImageViewer.SetLocalization(_currentLocalization.SourceQuad);
            LocalizationText.Text = string.IsNullOrWhiteSpace(_currentLocalization.Method)
                ? "—"
                : $"{_currentLocalization.Method} · {_currentLocalization.Confidence:P1}";
        }

        if (_currentRecord is null) return;

        ComparisonList.ItemsSource = _currentRecord.Comparisons;
        LineCountText.Text = $"{_currentRecord.Comparisons.Count} 项";
        MatchSummaryText.Text = $"{_currentRecord.MatchedLineCount}/{_currentRecord.TemplateLineCount} 通过";
        ImageViewer.SetIssues(_currentRecord.Comparisons);
        ReportButton.IsEnabled = !string.IsNullOrWhiteSpace(_currentHistoryDirectory);

        if (string.Equals(_currentRecord.Result, "OK", StringComparison.OrdinalIgnoreCase))
            ShowOk($"全部 {_currentRecord.TemplateLineCount} 项标准内容通过比对", $"检测耗时 {_currentRecord.ElapsedSeconds:F2} s");
        else
        {
            var failed = _currentRecord.Comparisons.Count(x => !x.IsMatch);
            ShowNg($"发现 {failed} 项差异", $"{_currentRecord.MatchedLineCount}/{_currentRecord.TemplateLineCount} 项标准内容通过 · {_currentRecord.ElapsedSeconds:F2} s");
        }
    }

    private void SyncActiveTabState()
    {
        if (_activeTab is null) return;
        _activeTab.Template = _template;
        _activeTab.SourceImagePath = _sourceImagePath;
        _activeTab.Localization = _currentLocalization;
        _activeTab.Record = _currentRecord;
        _activeTab.HistoryDirectory = _currentHistoryDirectory;
    }

    private void UpdateInspectionTabCount()
    {
        if (InspectionTabCountText is not null)
            InspectionTabCountText.Text = $"{_tabs.Count} 个检测任务";
    }

    private void ApplyTemplateToActiveTab(LoadedTemplate template)
    {
        _template = template;
        if (_activeTab is not null) _activeTab.Template = template;
        TemplatePathText.Text = template.Directory;
        ResultSubtitle.Text = $"模板包已载入 · {template.VisualLinesForComparison.Count} 行固定文字 + {template.LogicalFieldExpectations.Count} 个逻辑字段 + {template.ReferenceExpectations.Count} 项参考值";
        ResetDetectionResult();
        StatusText.Text = $"模板包已载入：{template.DisplayName} · 固定文字 {template.VisualLinesForComparison.Count} 行 · 逻辑字段 {template.LogicalFieldExpectations.Count} 个 · 参考值 {template.ReferenceExpectations.Count} 项";
        UpdateActionState();
    }

    private void OpenImagesInTabs(IEnumerable<string> paths, LoadedTemplate? forcedTemplate = null)
    {
        var images = paths
            .Where(File.Exists)
            .Where(IsSupportedImage)
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (images.Count == 0) return;

        var inheritedTemplate = forcedTemplate ?? _activeTab?.Template ?? _template;
        InspectionWorkspaceTab? firstOpened = null;

        foreach (var image in images)
        {
            var existing = _tabs.FirstOrDefault(x => string.Equals(x.SourceImagePath, image, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                if (forcedTemplate is not null) existing.Template = forcedTemplate;
                firstOpened ??= existing;
                continue;
            }

            InspectionWorkspaceTab tab;
            if (_activeTab is not null && string.IsNullOrWhiteSpace(_activeTab.SourceImagePath) && _activeTab.Record is null && firstOpened is null)
            {
                tab = _activeTab;
            }
            else
            {
                tab = new InspectionWorkspaceTab();
                _tabs.Add(tab);
            }

            if (inheritedTemplate is not null) tab.Template = inheritedTemplate;
            tab.SourceImagePath = image;
            tab.Localization = null;
            tab.Record = null;
            tab.HistoryDirectory = null;
            firstOpened ??= tab;
        }

        UpdateInspectionTabCount();
        if (firstOpened is not null)
        {
            SelectInspectionTab(firstOpened);
            _preferences.RememberImageFile(firstOpened.SourceImagePath!);
        }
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
        InspectionTabs.IsEnabled = !busy;
        UpdateActionState();
    }

    private void UpdateActionState()
    {
        DetectButton.IsEnabled = !_busy && _template is not null && !string.IsNullOrWhiteSpace(_sourceImagePath) && _ocrService is not null;
        ReportButton.IsEnabled = !_busy && _currentRecord is not null && !string.IsNullOrWhiteSpace(_currentHistoryDirectory);
    }

    private void ResetDetectionResult(bool clearActiveTabState = true)
    {
        _currentLocalization = null;
        _currentRecord = null;
        _currentHistoryDirectory = null;
        if (clearActiveTabState && _activeTab is not null)
        {
            _activeTab.Localization = null;
            _activeTab.Record = null;
            _activeTab.HistoryDirectory = null;
        }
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
