using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using PdfTemplateManager.Models;
using PdfTemplateManager.Services;
using PdfTemplateManager.Utils;

namespace PdfTemplateManager;

public partial class MainWindow : Window
{
    private readonly PdfRenderService _pdfRenderService = new();
    private readonly OcrModelResolver _modelResolver = new();
    private readonly TemplateSaveService _templateSaveService = new();
    private readonly ObservableCollection<PdfWorkspaceTab> _tabs = [];

    private PdfWorkspaceTab? _activeTab;
    private PdfDocumentInfo? _document;
    private int _pageIndex;
    private SelectionRegion? _selection;
    private ModelBundle? _modelBundle;
    private PaddleOcrService? _ocrService;
    private OcrResult? _ocrResult;
    private RenderedImage? _cachedRoiImage;
    private SelectionRegion? _cachedSelection;
    private int _cachedDpi;
    private int _cachedPageIndex = -1;
    private bool _busy;
    private bool _restoringWorkspace;
    private bool _suppressTabSelectionEvent;
    private CancellationTokenSource? _operationCts;

    public MainWindow()
    {
        InitializeComponent();
        PdfTabs.ItemsSource = _tabs;
        PdfViewer.SelectionChanged += PdfViewer_OnSelectionChanged;
        PdfViewer.ZoomChanged += zoom =>
        {
            ZoomStatusText.Text = $"Zoom {zoom:P0}";
            Zoom100Button.Content = $"{zoom:P0}";
            if (!_restoringWorkspace && _activeTab is not null)
            {
                _activeTab.Zoom = zoom;
                _activeTab.HasViewState = true;
            }
        };

        Loaded += MainWindow_OnLoaded;
        UpdateTabCount();
    }

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        SetStatus("正在查找 PP-OCRv6 模型…", false);
        await ResolveModelsAsync(null, showFailureDialog: false);
        SetStatus("Ready");
    }

    private async void OpenPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dialog = new OpenFileDialog
        {
            Title = "选择一个或多个 PDF 模板文件",
            Filter = "PDF 文件 (*.pdf)|*.pdf|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };

        if (dialog.ShowDialog(this) != true) return;
        await OpenDocumentsAsync(dialog.FileNames);
    }

    private async Task OpenDocumentsAsync(IEnumerable<string> paths)
    {
        if (_busy) return;

        var candidates = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Where(path => File.Exists(path) && string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidates.Count == 0)
        {
            MessageBox.Show(this, "没有找到可以打开的 PDF 文件。", "未检测到 PDF", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        PdfWorkspaceTab? target = null;
        var failed = new List<string>();
        var addedCount = 0;

        await RunBusyAsync(candidates.Count == 1 ? "正在打开 PDF…" : $"正在打开 {candidates.Count} 个 PDF…", async token =>
        {
            foreach (var path in candidates)
            {
                token.ThrowIfCancellationRequested();

                var existing = _tabs.FirstOrDefault(tab => string.Equals(tab.FullPath, path, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    target = existing;
                    continue;
                }

                try
                {
                    var info = await _pdfRenderService.GetDocumentInfoAsync(path, token);
                    if (info.PageCount <= 0) throw new InvalidOperationException("PDF 没有可读取的页面。");

                    var tab = new PdfWorkspaceTab
                    {
                        Document = info,
                        PageIndex = 0,
                        Dpi = 600
                    };
                    _tabs.Add(tab);
                    target = tab;
                    addedCount++;
                    AppLogger.Info($"PDF workspace added: {path}, pages={info.PageCount}");
                }
                catch (Exception ex)
                {
                    failed.Add($"{Path.GetFileName(path)}：{ex.Message}");
                    AppLogger.Error($"Failed to open PDF workspace: {path}", ex);
                }
            }

            UpdateTabCount();
        }, "PDF 已加入工作区");

        if (target is not null)
        {
            _suppressTabSelectionEvent = true;
            PdfTabs.SelectedItem = target;
            _suppressTabSelectionEvent = false;
            await ActivateTabAsync(target, addedCount > 0 ? "PDF 已打开，可以框选标签区域" : "已切换到已打开的 PDF");
        }

        if (failed.Count > 0)
        {
            MessageBox.Show(this,
                "以下 PDF 未能打开：\n\n" + string.Join("\n", failed),
                "部分 PDF 打开失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void PdfTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressTabSelectionEvent || _busy) return;
        if (PdfTabs.SelectedItem is not PdfWorkspaceTab tab || ReferenceEquals(tab, _activeTab)) return;

        PersistCurrentTabState();
        await ActivateTabAsync(tab, "已切换 PDF 标签页");
    }

    private async Task ActivateTabAsync(PdfWorkspaceTab tab, string successStatus)
    {
        if (_busy) return;

        PersistCurrentTabState();
        _activeTab = tab;
        _document = tab.Document;
        _pageIndex = Math.Clamp(tab.PageIndex, 0, Math.Max(0, tab.Document.PageCount - 1));
        _selection = tab.Selection;
        _ocrResult = tab.OcrResult;
        _cachedRoiImage = tab.CachedRoiImage;
        _cachedSelection = tab.CachedSelection;
        _cachedDpi = tab.CachedDpi;
        _cachedPageIndex = tab.CachedPageIndex;

        _restoringWorkspace = true;
        try
        {
            DpiTextBox.Text = tab.Dpi.ToString();
            EmptyViewerOverlay.Visibility = Visibility.Collapsed;
            FileStatusText.Text = $"PDF：{tab.FullPath}";
            FileStatusText.ToolTip = tab.FullPath;
            RestoreOcrUiFromCurrentState();
        }
        finally
        {
            _restoringWorkspace = false;
        }

        await RunBusyAsync("正在切换 PDF…", async token =>
        {
            await RenderCurrentPageAsync(token, restoreWorkspace: true);
        }, successStatus);
    }

    private async void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button { Tag: PdfWorkspaceTab tab }) return;
        e.Handled = true;

        if (tab.HasOcrResult && !tab.TemplateSaved)
        {
            var answer = MessageBox.Show(this,
                $"“{tab.DisplayName}”已有 OCR 识别结果，但尚未保存模板。\n\n关闭标签页后，这些未保存结果会丢失。是否继续关闭？",
                "关闭 PDF 标签页", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;
        }

        var index = _tabs.IndexOf(tab);
        var wasActive = ReferenceEquals(tab, _activeTab);
        if (wasActive) PersistCurrentTabState();

        _suppressTabSelectionEvent = true;
        _tabs.Remove(tab);
        UpdateTabCount();

        PdfWorkspaceTab? next = null;
        if (_tabs.Count > 0)
            next = _tabs[Math.Clamp(index, 0, _tabs.Count - 1)];
        PdfTabs.SelectedItem = next;
        _suppressTabSelectionEvent = false;

        if (!wasActive) return;

        if (next is null)
        {
            ClearWorkspace();
            return;
        }

        await ActivateTabAsync(next, "已关闭 PDF 标签页");
    }

    private void PersistCurrentTabState()
    {
        if (_activeTab is null) return;
        _activeTab.PageIndex = _pageIndex;
        _activeTab.Selection = _selection;
        _activeTab.OcrResult = _ocrResult;
        _activeTab.Zoom = PdfViewer.Zoom;
        if (int.TryParse(DpiTextBox.Text.Trim(), out var dpi)) _activeTab.Dpi = dpi;
        _activeTab.CachedRoiImage = _cachedRoiImage;
        _activeTab.CachedSelection = _cachedSelection;
        _activeTab.CachedDpi = _cachedDpi;
        _activeTab.CachedPageIndex = _cachedPageIndex;
    }

    private async Task RenderCurrentPageAsync(CancellationToken token, bool restoreWorkspace = false)
    {
        if (_document is null) return;
        var image = await _pdfRenderService.RenderPageAsync(_document.Path, _pageIndex, 144, token);
        token.ThrowIfCancellationRequested();
        var source = ImageSourceHelper.FromPngBytes(image.PngBytes);

        await Dispatcher.InvokeAsync(() =>
        {
            _restoringWorkspace = true;
            try
            {
                var restoreView = restoreWorkspace && _activeTab is { HasViewState: true };
                PdfViewer.SetImage(source, autoFit: !restoreView);
                PdfViewer.RestoreSelection(_selection, notify: false);
                if (restoreView && _activeTab is not null)
                    PdfViewer.RestoreZoom(_activeTab.Zoom);
                PdfViewer.ClearHighlight();
                UpdatePageUi();
                RestoreOcrUiFromCurrentState();
            }
            finally
            {
                _restoringWorkspace = false;
            }
        });
    }

    private async void PreviousPage_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _document is null || _pageIndex <= 0) return;
        _pageIndex--;
        if (_activeTab is not null) _activeTab.PageIndex = _pageIndex;
        ResetPageState();
        await RunBusyAsync("正在渲染上一页…", token => RenderCurrentPageAsync(token), "页面已就绪");
    }

    private async void NextPage_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _document is null || _pageIndex >= _document.PageCount - 1) return;
        _pageIndex++;
        if (_activeTab is not null) _activeTab.PageIndex = _pageIndex;
        ResetPageState();
        await RunBusyAsync("正在渲染下一页…", token => RenderCurrentPageAsync(token), "页面已就绪");
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => PdfViewer.ZoomIn();
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => PdfViewer.ZoomOut();
    private void Zoom100_Click(object sender, RoutedEventArgs e) => PdfViewer.ResetZoom();
    private void Fit_Click(object sender, RoutedEventArgs e) => PdfViewer.FitToView();

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        PdfViewer.ClearSelection();
        PdfViewer.ClearHighlight();
    }

    private void PdfViewer_OnSelectionChanged(SelectionRegion? selection)
    {
        _selection = selection;
        if (_restoringWorkspace) return;

        if (_activeTab is not null)
        {
            _activeTab.Selection = selection;
            _activeTab.OcrResult = null;
            _activeTab.TemplateSaved = false;
        }

        InvalidateRoiCache();
        _ocrResult = null;
        OcrList.ItemsSource = null;
        CopyAllButton.IsEnabled = false;
        OcrCountText.Text = "0 行";
        OcrSummaryText.Text = selection is null ? "框选标签区域后运行 PP-OCRv6" : "ROI 已选择，可导出或运行 OCR";
        OcrTimeText.Text = string.Empty;
        SaveTemplateButton.IsEnabled = false;
        ExportButton.IsEnabled = !_busy && _document is not null && selection is { IsValid: true };
        OcrButton.IsEnabled = !_busy && _document is not null && selection is { IsValid: true };

        UpdateRoiInfo(selection);
    }

    private void UpdateRoiInfo(SelectionRegion? selection)
    {
        if (selection is null)
        {
            RoiInfoText.Text = "ROI：未选择";
            RoiInfoText.ToolTip = null;
            return;
        }

        if (_document is not null && _pageIndex >= 0 && _pageIndex < _document.PageSizes.Count)
        {
            var bounds = CoordinateTransform.ToPdfBounds(selection, _document.PageSizes[_pageIndex]);
            RoiInfoText.Text = $"ROI：X {bounds.X:F1} pt · Y {bounds.Y:F1} pt · W {bounds.Width:F1} pt · H {bounds.Height:F1} pt";
            RoiInfoText.ToolTip = $"归一化：X {selection.NormalizedX:F6}, Y {selection.NormalizedY:F6}, W {selection.NormalizedWidth:F6}, H {selection.NormalizedHeight:F6}";
        }
        else
        {
            RoiInfoText.Text = $"ROI：X {selection.NormalizedX:P1} · Y {selection.NormalizedY:P1} · W {selection.NormalizedWidth:P1} · H {selection.NormalizedHeight:P1}";
            RoiInfoText.ToolTip = null;
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidateRegion(out var dpi)) return;

        var dialog = new SaveFileDialog
        {
            Title = "导出高清 ROI",
            Filter = "PNG 图像 (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = $"{Path.GetFileNameWithoutExtension(_document!.Path)}_p{_pageIndex + 1}_{dpi}dpi.png"
        };
        if (dialog.ShowDialog(this) != true) return;

        await RunBusyAsync($"正在按 {dpi} DPI 从原 PDF 渲染 ROI…", async token =>
        {
            var image = await GetOrRenderRoiAsync(dpi, token);
            await File.WriteAllBytesAsync(dialog.FileName, image.PngBytes, token);
            AppLogger.Info($"ROI exported: {dialog.FileName}, {image.PixelWidth}x{image.PixelHeight}, {dpi} DPI");
            Dispatcher.Invoke(() =>
            {
                SetStatus($"高清 PNG 已导出：{image.PixelWidth} × {image.PixelHeight} px");
                var result = MessageBox.Show(this,
                    $"高清区域已导出为单独 PNG。\n\n文件：\n{dialog.FileName}\n\n尺寸：{image.PixelWidth} × {image.PixelHeight} px\nDPI：{dpi}\n\n注意：此操作只导出 PNG，不会生成 JSON 或逐行截图。\n\n是否打开文件位置？",
                    "高清 PNG 导出完成", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (result == MessageBoxResult.Yes) OpenFileLocation(dialog.FileName);
            });
        });
    }

    private async void Ocr_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidateRegion(out var dpi)) return;

        if (_modelBundle is null)
        {
            var resolved = await ResolveModelsAsync(null, showFailureDialog: true);
            if (!resolved) return;
        }

        await RunBusyAsync("正在加载 PP-OCRv6 并识别…", async token =>
        {
            if (_ocrService is null)
            {
                var bundle = _modelBundle ?? throw new InvalidOperationException("OCR 模型尚未配置。");
                _ocrService = await Task.Run(() => new PaddleOcrService(bundle), token);
                AppLogger.Info(_ocrService.GetMetadataSummary());
            }

            var roiImage = await GetOrRenderRoiAsync(dpi, token);
            var result = await _ocrService.RecognizeAsync(roiImage, token);
            var selection = _selection ?? throw new InvalidOperationException("ROI 已失效。");

            foreach (var line in result.Lines)
            {
                line.PageNormalizedPolygon = CoordinateTransform.RoiPolygonToPageNormalized(
                    line.Polygon, result.ImageWidth, result.ImageHeight, selection);
            }

            _ocrResult = result;
            if (_activeTab is not null)
            {
                _activeTab.OcrResult = result;
                _activeTab.TemplateSaved = false;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                OcrList.ItemsSource = result.Lines;
                OcrCountText.Text = $"{result.Lines.Count} 行";
                OcrSummaryText.Text = result.Lines.Count == 0 ? "未检测到文字，请检查 ROI 或模型" : "PP-OCRv6 识别完成";
                OcrTimeText.Text = $"{result.Elapsed.TotalSeconds:F2} s";
                CopyAllButton.IsEnabled = result.Lines.Count > 0;
                SaveTemplateButton.IsEnabled = result.Lines.Count > 0;
                SetStatus(result.Lines.Count == 0 ? "OCR 完成：0 行" : $"OCR 完成：{result.Lines.Count} 行");
            });
        });
    }

    private async void SaveTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selection is null || _ocrResult is null || _ocrResult.Lines.Count == 0) return;
        if (!TryGetDpi(out var dpi)) return;

        await RunBusyAsync("正在保存模板 JSON 和逐行截图…", async token =>
        {
            var roiImage = await GetOrRenderRoiAsync(dpi, token);
            var pageSize = _document.PageSizes[_pageIndex];
            var pdfBounds = CoordinateTransform.ToPdfBounds(_selection, pageSize);

            var data = new TemplateData
            {
                SourcePdf = Path.GetFileName(_document.Path),
                SourcePdfPath = _document.Path,
                Page = _pageIndex + 1,
                Dpi = dpi,
                PdfPage = new PdfPageInfo
                {
                    WidthPoints = pageSize.Width,
                    HeightPoints = pageSize.Height
                },
                Region = new TemplateRegion
                {
                    XPoints = pdfBounds.X,
                    YPoints = pdfBounds.Y,
                    WidthPoints = pdfBounds.Width,
                    HeightPoints = pdfBounds.Height,
                    NormalizedX = _selection.NormalizedX,
                    NormalizedY = _selection.NormalizedY,
                    NormalizedWidth = _selection.NormalizedWidth,
                    NormalizedHeight = _selection.NormalizedHeight
                },
                Lines = _ocrResult.Lines
            };

            var directory = await _templateSaveService.SaveAsync(data, roiImage, token);
            if (_activeTab is not null) _activeTab.TemplateSaved = true;
            Dispatcher.Invoke(() =>
            {
                SetStatus("模板已保存");
                var result = MessageBox.Show(this,
                    $"完整模板包已保存。\n\n模板目录：\n{directory}\n\n内容：\n• roi.png：当前 ROI 高清图\n• result.json：OCR 文字、坐标与置信度\n• lines\\：逐行文字截图\n\n是否立即打开这个模板目录？",
                    "模板保存完成", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (result == MessageBoxResult.Yes) OpenFolder(directory);
            });
        });
    }

    private async void ChooseModelFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dialog = new OpenFolderDialog
        {
            Title = "选择包含 PP-OCRv6 ONNX 模型的目录",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        await ResolveModelsAsync(dialog.FolderName, showFailureDialog: true);
    }

    private async Task<bool> ResolveModelsAsync(string? preferredRoot, bool showFailureDialog)
    {
        SetModelBadge("正在查找模型…", false, null);
        var bundle = await Task.Run(() => _modelResolver.Resolve(preferredRoot));
        if (bundle is null)
        {
            _modelBundle = null;
            _ocrService?.Dispose();
            _ocrService = null;
            SetModelBadge("模型未配置", false, false);
            if (showFailureDialog)
            {
                MessageBox.Show(this,
                    "没有找到完整的 PP-OCRv6 ONNX Det + Rec + 字典。\n\n请选择老师提供的 paddle-models-onnx、det-medium/rec-medium 或 PP-OCRv6 模型根目录。\n程序不会改用在线 OCR 或 Tesseract。",
                    "模型未找到", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return false;
        }

        if (_modelBundle?.DetectionModelPath != bundle.DetectionModelPath || _modelBundle?.RecognitionModelPath != bundle.RecognitionModelPath)
        {
            _ocrService?.Dispose();
            _ocrService = null;
        }
        _modelBundle = bundle;
        var label = $"PP-OCRv6 Ready · {Path.GetFileName(Path.GetDirectoryName(bundle.DetectionModelPath))}";
        SetModelBadge(label, false, true);
        ModelBadge.ToolTip = $"Det: {bundle.DetectionModelPath}\nRec: {bundle.RecognitionModelPath}\nDict: {bundle.DictionaryPath ?? "embedded in config"}";
        return true;
    }

    private async Task<RenderedImage> GetOrRenderRoiAsync(int dpi, CancellationToken token)
    {
        var document = _document ?? throw new InvalidOperationException("请先打开 PDF。");
        var selection = _selection ?? throw new InvalidOperationException("请先框选区域。");

        if (_cachedRoiImage is not null && _cachedSelection == selection && _cachedDpi == dpi && _cachedPageIndex == _pageIndex)
            return _cachedRoiImage;

        var bounds = CoordinateTransform.ToPdfBounds(selection, document.PageSizes[_pageIndex]);
        var image = await _pdfRenderService.RenderRegionAsync(document.Path, _pageIndex, bounds, dpi, token);
        _cachedRoiImage = image;
        _cachedSelection = selection;
        _cachedDpi = dpi;
        _cachedPageIndex = _pageIndex;

        if (_activeTab is not null)
        {
            _activeTab.CachedRoiImage = image;
            _activeTab.CachedSelection = selection;
            _activeTab.CachedDpi = dpi;
            _activeTab.CachedPageIndex = _pageIndex;
        }
        return image;
    }

    private bool TryValidateRegion(out int dpi)
    {
        dpi = 600;
        if (_document is null)
        {
            MessageBox.Show(this, "请先打开 PDF。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        if (_selection is not { IsValid: true })
        {
            MessageBox.Show(this, "请先在 PDF 页面中拖动鼠标框选模板区域。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        return TryGetDpi(out dpi);
    }

    private bool TryGetDpi(out int dpi)
    {
        if (!int.TryParse(DpiTextBox.Text.Trim(), out dpi) || dpi < 72 || dpi > 1200)
        {
            MessageBox.Show(this, "DPI 必须是 72～1200 之间的整数。", "DPI 无效", MessageBoxButton.OK, MessageBoxImage.Warning);
            DpiTextBox.Focus();
            return false;
        }
        return true;
    }

    private void DpiTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (DpiStatusText is null) return;
        DpiStatusText.Text = $"DPI {DpiTextBox.Text}";
        if (_restoringWorkspace) return;

        if (int.TryParse(DpiTextBox.Text.Trim(), out var dpi) && _activeTab is not null)
            _activeTab.Dpi = dpi;

        InvalidateRoiCache();
        _ocrResult = null;
        if (_activeTab is not null)
        {
            _activeTab.OcrResult = null;
            _activeTab.TemplateSaved = false;
        }
        if (OcrList is not null) OcrList.ItemsSource = null;
        if (CopyAllButton is not null) CopyAllButton.IsEnabled = false;
        if (SaveTemplateButton is not null) SaveTemplateButton.IsEnabled = false;
    }

    private void OcrList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OcrList.SelectedItem is OcrLine line && line.PageNormalizedPolygon.Count >= 3)
            PdfViewer.SetHighlight(line.PageNormalizedPolygon);
        else
            PdfViewer.ClearHighlight();
    }

    private void CopyOcrLine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: OcrLine line } || string.IsNullOrWhiteSpace(line.Text)) return;
        CopyTextToClipboard(line.Text, $"已复制第 {line.Index:000} 行");
        e.Handled = true;
    }

    private void CopyAllOcr_Click(object sender, RoutedEventArgs e)
    {
        if (_ocrResult is not { Lines.Count: > 0 }) return;
        var text = string.Join(Environment.NewLine,
            _ocrResult.Lines.Select(line => line.Text).Where(value => !string.IsNullOrWhiteSpace(value)));
        if (string.IsNullOrWhiteSpace(text)) return;
        CopyTextToClipboard(text, $"已复制全部 OCR 文字（{_ocrResult.Lines.Count} 行）");
    }

    private void CopyTextToClipboard(string text, string successStatus)
    {
        try
        {
            Clipboard.SetText(text);
            SetStatus(successStatus);
        }
        catch (Exception ex)
        {
            AppLogger.Warning($"Clipboard copy failed: {ex.Message}");
            MessageBox.Show(this, $"复制失败。\n\n{ex.Message}", "剪贴板不可用", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenTemplateFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.OutputDirectory);

    private static void OpenFileLocation(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                return;
            }

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory)) OpenFolder(directory);
        }
        catch (Exception ex)
        {
            AppLogger.Warning($"Failed to reveal file '{filePath}': {ex.Message}");
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory)) OpenFolder(directory);
        }
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLogger.Warning($"Failed to open folder '{path}': {ex.Message}");
        }
    }

    private void ResetPageState()
    {
        _selection = null;
        _ocrResult = null;
        InvalidateRoiCache();

        if (_activeTab is not null)
        {
            _activeTab.Selection = null;
            _activeTab.OcrResult = null;
            _activeTab.TemplateSaved = false;
            _activeTab.HasViewState = false;
        }

        _restoringWorkspace = true;
        try
        {
            PdfViewer.ClearSelection();
            PdfViewer.ClearHighlight();
        }
        finally
        {
            _restoringWorkspace = false;
        }

        OcrList.ItemsSource = null;
        CopyAllButton.IsEnabled = false;
        OcrCountText.Text = "0 行";
        OcrSummaryText.Text = "框选标签区域后运行 PP-OCRv6";
        OcrTimeText.Text = string.Empty;
        SaveTemplateButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        OcrButton.IsEnabled = false;
        RoiInfoText.Text = "ROI：未选择";
        RoiInfoText.ToolTip = null;
        UpdatePageUi();
    }

    private void RestoreOcrUiFromCurrentState()
    {
        UpdateRoiInfo(_selection);
        if (_ocrResult is { Lines.Count: > 0 })
        {
            OcrList.ItemsSource = _ocrResult.Lines;
            OcrCountText.Text = $"{_ocrResult.Lines.Count} 行";
            OcrSummaryText.Text = "PP-OCRv6 识别结果已恢复";
            OcrTimeText.Text = $"{_ocrResult.Elapsed.TotalSeconds:F2} s";
            CopyAllButton.IsEnabled = !_busy;
            SaveTemplateButton.IsEnabled = !_busy;
        }
        else
        {
            OcrList.ItemsSource = null;
            OcrCountText.Text = "0 行";
            OcrSummaryText.Text = _selection is { IsValid: true } ? "ROI 已选择，可导出或运行 OCR" : "框选标签区域后运行 PP-OCRv6";
            OcrTimeText.Text = string.Empty;
            CopyAllButton.IsEnabled = false;
            SaveTemplateButton.IsEnabled = false;
        }

        ExportButton.IsEnabled = !_busy && _document is not null && _selection is { IsValid: true };
        OcrButton.IsEnabled = !_busy && _document is not null && _selection is { IsValid: true };
    }

    private void UpdatePageUi()
    {
        var count = _document?.PageCount ?? 0;
        var page = count == 0 ? 0 : _pageIndex + 1;
        PageCounterText.Text = $"{page} / {count}";
        PageStatusText.Text = $"Page {page}/{count}";
        PreviousPageButton.IsEnabled = !_busy && _document is not null && _pageIndex > 0;
        NextPageButton.IsEnabled = !_busy && _document is not null && _pageIndex < count - 1;
    }

    private void UpdateTabCount()
    {
        if (TabCountText is null) return;
        TabCountText.Text = $"{_tabs.Count} 个 PDF";
    }

    private void InvalidateRoiCache()
    {
        _cachedRoiImage = null;
        _cachedSelection = null;
        _cachedDpi = 0;
        _cachedPageIndex = -1;
        if (_activeTab is not null)
        {
            _activeTab.CachedRoiImage = null;
            _activeTab.CachedSelection = null;
            _activeTab.CachedDpi = 0;
            _activeTab.CachedPageIndex = -1;
        }
    }

    private void ClearWorkspace()
    {
        _activeTab = null;
        _document = null;
        _pageIndex = 0;
        _selection = null;
        _ocrResult = null;
        _cachedRoiImage = null;
        _cachedSelection = null;
        _cachedDpi = 0;
        _cachedPageIndex = -1;

        _restoringWorkspace = true;
        try
        {
            PdfViewer.ClearImage();
            OcrList.ItemsSource = null;
            DpiTextBox.Text = "600";
        }
        finally
        {
            _restoringWorkspace = false;
        }

        EmptyViewerOverlay.Visibility = Visibility.Visible;
        FileStatusText.Text = "PDF：未打开";
        FileStatusText.ToolTip = null;
        OcrCountText.Text = "0 行";
        OcrSummaryText.Text = "先打开 PDF，然后框选标签区域";
        OcrTimeText.Text = string.Empty;
        RoiInfoText.Text = "ROI：未选择";
        CopyAllButton.IsEnabled = false;
        SaveTemplateButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        OcrButton.IsEnabled = false;
        ZoomStatusText.Text = "Zoom 100%";
        Zoom100Button.Content = "100%";
        UpdatePageUi();
        SetStatus("Ready");
    }

    private async Task RunBusyAsync(string message, Func<CancellationToken, Task> action, string? successStatus = null)
    {
        if (_busy) return;
        _busy = true;
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        SetBusyUi(true, message);
        SetStatus(message, false);

        try
        {
            await action(_operationCts.Token);
            if (!string.IsNullOrWhiteSpace(successStatus))
                SetStatus(successStatus);
            else if (string.Equals(StatusText.Text, message, StringComparison.Ordinal))
                SetStatus("Ready");
        }
        catch (OperationCanceledException)
        {
            SetStatus("操作已取消", false);
        }
        catch (Exception ex)
        {
            AppLogger.Error(message, ex);
            SetStatus("操作失败", true);
            MessageBox.Show(this,
                $"{message}\n\n{ex.Message}\n\n详细信息已写入 logs 目录。",
                "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _busy = false;
            SetBusyUi(false, string.Empty);
            UpdatePageUi();
            ExportButton.IsEnabled = _document is not null && _selection is { IsValid: true };
            OcrButton.IsEnabled = _document is not null && _selection is { IsValid: true };
            CopyAllButton.IsEnabled = _ocrResult is { Lines.Count: > 0 };
            SaveTemplateButton.IsEnabled = _ocrResult is { Lines.Count: > 0 };
        }
    }

    private void SetBusyUi(bool busy, string message)
    {
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        BusyText.Text = message;
        PdfViewer.IsEnabled = !busy;
        ToolbarGrid.IsEnabled = !busy;
        PdfTabs.IsEnabled = !busy;
        OpenPdfButton.IsEnabled = !busy;
        ExportButton.IsEnabled = !busy && _document is not null && _selection is { IsValid: true };
        OcrButton.IsEnabled = !busy && _document is not null && _selection is { IsValid: true };
        CopyAllButton.IsEnabled = !busy && _ocrResult is { Lines.Count: > 0 };
        SaveTemplateButton.IsEnabled = !busy && _ocrResult is { Lines.Count: > 0 };
    }

    private void SetStatus(string text, bool error = false)
    {
        StatusText.Text = text;
        StatusDot.Fill = (Brush)FindResource(error ? "DangerBrush" : "SuccessBrush");
    }

    private void SetModelBadge(string text, bool working, bool? success)
    {
        ModelBadgeText.Text = text;
        ModelDot.Fill = (Brush)FindResource(success switch
        {
            true => "SuccessBrush",
            false => "DangerBrush",
            null => working ? "AccentBrush" : "MutedForegroundBrush"
        });
        ModelBadge.Background = (Brush)FindResource(success switch
        {
            true => "SuccessSoftBrush",
            false => "DangerSoftBrush",
            null => "SubtleBrush"
        });
    }

    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
    {
        UpdateDragDropState(e);
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        UpdateDragDropState(e);
    }

    private void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (_busy || !TryGetDroppedPdfFiles(e, out var files)) return;
        e.Handled = true;
        await OpenDocumentsAsync(files);
    }

    private void UpdateDragDropState(DragEventArgs e)
    {
        if (_busy)
        {
            e.Effects = DragDropEffects.None;
            DropOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }

        var valid = TryGetDroppedPdfFiles(e, out _);
        e.Effects = valid ? DragDropEffects.Copy : DragDropEffects.None;
        DropOverlay.Visibility = valid ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private static bool TryGetDroppedPdfFiles(DragEventArgs e, out string[] files)
    {
        files = [];
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return false;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] dropped) return false;

        files = dropped
            .Where(File.Exists)
            .Where(path => string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return files.Length > 0;
    }

    private void Window_OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            var unsaved = _tabs.Count(tab => tab.HasOcrResult && !tab.TemplateSaved);
            if (unsaved > 0)
            {
                var answer = MessageBox.Show(this,
                    $"当前还有 {unsaved} 个 PDF 标签页存在尚未保存的 OCR 结果。\n\n确定退出程序吗？",
                    "存在未保存的模板结果", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }

            _operationCts?.Cancel();
            _operationCts?.Dispose();
            _ocrService?.Dispose();
        }
        catch
        {
            // Closing must remain best effort.
        }
    }
}
