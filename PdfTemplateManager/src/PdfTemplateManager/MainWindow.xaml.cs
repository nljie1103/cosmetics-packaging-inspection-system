using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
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
    private CancellationTokenSource? _operationCts;

    public MainWindow()
    {
        InitializeComponent();
        PdfViewer.SelectionChanged += PdfViewer_OnSelectionChanged;
        PdfViewer.ZoomChanged += zoom =>
        {
            ZoomStatusText.Text = $"Zoom {zoom:P0}";
            Zoom100Button.Content = $"{zoom:P0}";
        };

        Loaded += MainWindow_OnLoaded;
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
            Title = "选择 PDF 模板文件",
            Filter = "PDF 文件 (*.pdf)|*.pdf|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true) return;
        await OpenDocumentAsync(dialog.FileName);
    }

    private async Task OpenDocumentAsync(string path)
    {
        await RunBusyAsync("正在打开 PDF…", async token =>
        {
            var info = await _pdfRenderService.GetDocumentInfoAsync(path, token);
            if (info.PageCount <= 0) throw new InvalidOperationException("该 PDF 没有可读取的页面。");

            _document = info;
            _pageIndex = 0;
            ResetPageState();
            await RenderCurrentPageAsync(token);
            Dispatcher.Invoke(() =>
            {
                EmptyViewerOverlay.Visibility = Visibility.Collapsed;
                FileStatusText.Text = $"PDF：{path}";
                FileStatusText.ToolTip = path;
            });
            AppLogger.Info($"PDF opened: {path}, pages={info.PageCount}");
        }, "PDF 已打开，可以在左侧拖动框选标签区域");
    }

    private async Task RenderCurrentPageAsync(CancellationToken token)
    {
        if (_document is null) return;
        var image = await _pdfRenderService.RenderPageAsync(_document.Path, _pageIndex, 144, token);
        token.ThrowIfCancellationRequested();
        var source = ImageSourceHelper.FromPngBytes(image.PngBytes);
        await Dispatcher.InvokeAsync(() =>
        {
            PdfViewer.SetImage(source);
            UpdatePageUi();
        });
    }

    private async void PreviousPage_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _document is null || _pageIndex <= 0) return;
        _pageIndex--;
        ResetPageState();
        await RunBusyAsync("正在渲染上一页…", RenderCurrentPageAsync, "页面已就绪");
    }

    private async void NextPage_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _document is null || _pageIndex >= _document.PageCount - 1) return;
        _pageIndex++;
        ResetPageState();
        await RunBusyAsync("正在渲染下一页…", RenderCurrentPageAsync, "页面已就绪");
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

        if (selection is null)
        {
            RoiInfoText.Text = "ROI：未选择";
        }
        else
        {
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
            FileName = $"{System.IO.Path.GetFileNameWithoutExtension(_document!.Path)}_p{_pageIndex + 1}_{dpi}dpi.png"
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
                SourcePdf = System.IO.Path.GetFileName(_document.Path),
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
        var label = $"PP-OCRv6 Ready · {System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(bundle.DetectionModelPath))}";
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
        InvalidateRoiCache();
        _ocrResult = null;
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
        PdfViewer.ClearSelection();
        PdfViewer.ClearHighlight();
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

    private void UpdatePageUi()
    {
        var count = _document?.PageCount ?? 0;
        var page = count == 0 ? 0 : _pageIndex + 1;
        PageCounterText.Text = $"{page} / {count}";
        PageStatusText.Text = $"Page {page}/{count}";
        PreviousPageButton.IsEnabled = !_busy && _document is not null && _pageIndex > 0;
        NextPageButton.IsEnabled = !_busy && _document is not null && _pageIndex < count - 1;
    }

    private void InvalidateRoiCache()
    {
        _cachedRoiImage = null;
        _cachedSelection = null;
        _cachedDpi = 0;
        _cachedPageIndex = -1;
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
            // Many operations update the status themselves (OCR/export/save).
            // For operations that do not, never leave a stale "正在..." status behind.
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
            SaveTemplateButton.IsEnabled = _ocrResult is { Lines.Count: > 0 };
        }
    }

    private void SetBusyUi(bool busy, string message)
    {
        BusyOverlay.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        BusyText.Text = message;
        PdfViewer.IsEnabled = !busy;
        ToolbarGrid.IsEnabled = !busy;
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

    private void Window_OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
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
