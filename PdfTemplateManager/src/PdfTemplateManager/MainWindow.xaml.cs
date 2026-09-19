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
using PdfTemplateManager.Views;

namespace PdfTemplateManager;

public partial class MainWindow : Window
{
    private readonly PdfRenderService _pdfRenderService = new();
    private readonly OcrModelResolver _modelResolver = new();
    private readonly TemplateSaveService _templateSaveService = new();
    private readonly UserPreferencesService _preferences = new();
    private readonly ObservableCollection<PdfWorkspaceTab> _tabs = [];

    private PdfWorkspaceTab? _activeTab;
    private PdfDocumentInfo? _document;
    private int _pageIndex;
    private List<SelectionRegion> _selections = [];
    private SelectionRegion? _selection; // region 1, retained as the backward-compatible primary visual template
    private List<LogicalField> _logicalFields = [];
    private ModelBundle? _modelBundle;
    private PaddleOcrService? _ocrService;
    private OcrResult? _ocrResult;
    private bool _busy;
    private bool _restoringWorkspace;
    private bool _suppressTabSelectionEvent;
    private CancellationTokenSource? _operationCts;
    private readonly SemaphoreSlim _ocrGate = new(1, 1);
    private readonly Dictionary<Guid, CancellationTokenSource> _tabOcrOperations = [];
    private string _globalBusyMessage = string.Empty;

    public MainWindow()
    {
        InitializeComponent();
        PdfTabs.ItemsSource = _tabs;
        PdfViewer.SelectionsChanged += PdfViewer_OnSelectionsChanged;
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
        await ResolveModelsAsync(_preferences.PreferredModelRoot, showFailureDialog: false);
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
        _selections = tab.Selections.ToList();
        _selection = _selections.FirstOrDefault();
        _logicalFields = tab.LogicalFields.Select(CloneLogicalField).ToList();
        _ocrResult = tab.OcrResult;
        if (_ocrResult is not null)
            _ocrResult.LogicalFields.Clear();
        if (_ocrResult is not null)
            _ocrResult.LogicalFields.AddRange(_logicalFields.Select(CloneLogicalField));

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
        ApplyBusyUi();
        if (tab.IsBusy) SetStatus(tab.BusyMessage, false);
        else if (tab.HasBackgroundError) SetStatus($"后台 OCR 失败：{tab.BackgroundErrorMessage}", true);
    }

    private async void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button { Tag: PdfWorkspaceTab tab }) return;
        e.Handled = true;
        if (tab.IsBusy)
        {
            MessageBox.Show(this, "该 PDF 标签页正在后台处理。请等待任务完成后再关闭。\n\n你可以直接切换到其他标签页继续工作。",
                "任务处理中", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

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
        _activeTab.Selections = _selections.ToList();
        _activeTab.LogicalFields = _logicalFields.Select(CloneLogicalField).ToList();
        _activeTab.OcrResult = _ocrResult;
        _activeTab.Zoom = PdfViewer.Zoom;
        if (int.TryParse(DpiTextBox.Text.Trim(), out var dpi)) _activeTab.Dpi = dpi;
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
                PdfViewer.RestoreSelections(_selections, notify: false);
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
        if (_busy || _activeTab?.IsBusy == true || _document is null || _pageIndex <= 0) return;
        _pageIndex--;
        if (_activeTab is not null) _activeTab.PageIndex = _pageIndex;
        ResetPageState();
        await RunBusyAsync("正在渲染上一页…", token => RenderCurrentPageAsync(token), "页面已就绪");
    }

    private async void NextPage_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _activeTab?.IsBusy == true || _document is null || _pageIndex >= _document.PageCount - 1) return;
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
        if (_busy || _activeTab?.IsBusy == true) return;
        PdfViewer.ClearSelections();
        PdfViewer.ClearHighlight();
    }

    private void PdfViewer_OnSelectionsChanged(IReadOnlyList<SelectionRegion> selections)
    {
        if (_activeTab?.IsBusy == true && !_restoringWorkspace) return;
        _selections = selections.Where(x => x.IsValid).ToList();
        _selection = _selections.FirstOrDefault();
        if (_restoringWorkspace) return;

        if (_activeTab is not null)
        {
            _activeTab.Selections = _selections.ToList();
            _activeTab.LogicalFields = [];
            _activeTab.OcrResult = null;
            _activeTab.TemplateSaved = false;
        }

        _logicalFields.Clear();
        _ocrResult = null;
        OcrList.ItemsSource = null;
        CopyAllButton.IsEnabled = false;
        MergeFieldButton.IsEnabled = false;
        UnmergeFieldButton.IsEnabled = false;
        OcrCountText.Text = "0 行";
        OcrSummaryText.Text = _selections.Count switch
        {
            0 => "左键框选主标签区域后运行 PP-OCRv6",
            1 => "已选择 1 个定位模板区域；可 Ctrl+左键继续追加参考文字区域",
            _ => $"已选择 {_selections.Count} 个区域：区域 1 用于定位，其余区域作为参考文字"
        };
        OcrTimeText.Text = string.Empty;
        SaveTemplateButton.IsEnabled = false;
        var interactionBusy = _busy || _activeTab?.IsBusy == true;
        ExportButton.IsEnabled = !interactionBusy && _document is not null && _selections.Count > 0;
        OcrButton.IsEnabled = !interactionBusy && _document is not null && _selections.Count > 0;

        UpdateRoiInfo();
    }

    private void UpdateRoiInfo()
    {
        if (_selections.Count == 0)
        {
            RoiInfoText.Text = "ROI：未选择";
            RoiInfoText.ToolTip = null;
            return;
        }

        RoiInfoText.Text = _selections.Count == 1
            ? "1 个区域 · 区域 1 = 定位模板"
            : $"{_selections.Count} 个区域 · 区域 1 = 定位模板 · 其余 {_selections.Count - 1} 个 = 参考文字";

        if (_document is not null && _pageIndex >= 0 && _pageIndex < _document.PageSizes.Count)
        {
            var pageSize = _document.PageSizes[_pageIndex];
            var details = _selections.Select((selection, index) =>
            {
                var bounds = CoordinateTransform.ToPdfBounds(selection, pageSize);
                var role = index == 0 ? "定位模板" : "参考文字";
                return $"区域 {index + 1}（{role}）：X {bounds.X:F1} pt, Y {bounds.Y:F1} pt, W {bounds.Width:F1} pt, H {bounds.Height:F1} pt";
            });
            RoiInfoText.ToolTip = string.Join(Environment.NewLine, details);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidateRegion(out var dpi)) return;
        var selections = _selections.ToList();
        if (selections.Count == 1)
        {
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
                var image = await RenderSelectionAsync(selections[0], dpi, token);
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
            return;
        }

        var folderDialog = new OpenFolderDialog
        {
            Title = $"选择文件夹，导出 {selections.Count} 个高清区域",
            Multiselect = false
        };
        if (folderDialog.ShowDialog(this) != true) return;
        var folder = folderDialog.FolderName;

        await RunBusyAsync($"正在按 {dpi} DPI 导出 {selections.Count} 个区域…", async token =>
        {
            for (var i = 0; i < selections.Count; i++)
            {
                var image = await RenderSelectionAsync(selections[i], dpi, token);
                var role = i == 0 ? "visual_template" : "reference_text";
                var file = Path.Combine(folder, $"region_{i + 1:000}_{role}_{dpi}dpi.png");
                await File.WriteAllBytesAsync(file, image.PngBytes, token);
            }
            Dispatcher.Invoke(() =>
            {
                SetStatus($"已导出 {selections.Count} 个高清区域");
                var answer = MessageBox.Show(this,
                    $"已导出 {selections.Count} 个高清 PNG。\n\n区域 1：定位模板\n区域 2+：参考文字\n\n目录：\n{folder}\n\n是否打开目录？",
                    "多区域导出完成", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (answer == MessageBoxResult.Yes) OpenFolder(folder);
            });
        });
    }

    private async void Ocr_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidateRegion(out var dpi) || _activeTab is null || _document is null) return;
        if (_activeTab.IsBusy) return;

        var sourceTab = _activeTab;
        var sourceDocument = _document;
        var sourcePageIndex = _pageIndex;
        var sourceSelections = _selections.ToList();

        if (_modelBundle is null)
        {
            var resolved = await ResolveModelsAsync(_preferences.PreferredModelRoot, showFailureDialog: true);
            if (!resolved) return;
        }

        var cts = new CancellationTokenSource();
        _tabOcrOperations[sourceTab.Id] = cts;
        sourceTab.HasBackgroundError = false;
        sourceTab.BackgroundErrorMessage = string.Empty;
        SetTabBusy(sourceTab, true, "等待 OCR 资源…");

        var gateEntered = false;
        try
        {
            await _ocrGate.WaitAsync(cts.Token);
            gateEntered = true;
            SetTabBusy(sourceTab, true, $"正在识别 {sourceSelections.Count} 个区域…");

            if (_ocrService is null)
            {
                var bundle = _modelBundle ?? throw new InvalidOperationException("OCR 模型尚未配置。");
                _ocrService = await Task.Run(() => new PaddleOcrService(bundle), cts.Token);
                AppLogger.Info(_ocrService.GetMetadataSummary());
            }

            var combinedLines = new List<OcrLine>();
            var regionResults = new List<OcrRegionResult>();
            var totalElapsed = TimeSpan.Zero;
            var globalIndex = 1;
            var primaryWidth = 0;
            var primaryHeight = 0;

            for (var regionIndex = 0; regionIndex < sourceSelections.Count; regionIndex++)
            {
                cts.Token.ThrowIfCancellationRequested();
                var selection = sourceSelections[regionIndex];
                var role = regionIndex == 0 ? TemplateRegionRoles.VisualTemplate : TemplateRegionRoles.ReferenceText;
                var name = regionIndex == 0 ? "标签主体" : $"参考文字 {regionIndex}";
                SetTabBusy(sourceTab, true, $"OCR {regionIndex + 1}/{sourceSelections.Count} · {name}");

                var image = await RenderSelectionAsync(sourceDocument, sourcePageIndex, selection, dpi, cts.Token);
                var result = await _ocrService.RecognizeAsync(image, cts.Token);
                totalElapsed += result.Elapsed;
                if (regionIndex == 0)
                {
                    primaryWidth = result.ImageWidth;
                    primaryHeight = result.ImageHeight;
                }

                foreach (var line in result.Lines)
                {
                    line.Index = globalIndex++;
                    line.RegionIndex = regionIndex + 1;
                    line.RegionRole = role;
                    line.RegionName = name;
                    line.LogicalFieldId = string.Empty;
                    line.LogicalFieldText = string.Empty;
                    line.PageNormalizedPolygon = CoordinateTransform.RoiPolygonToPageNormalized(
                        line.Polygon, result.ImageWidth, result.ImageHeight, selection);
                    combinedLines.Add(line);
                }

                regionResults.Add(new OcrRegionResult
                {
                    Index = regionIndex + 1,
                    Name = name,
                    Role = role,
                    Selection = selection,
                    Lines = result.Lines,
                    RenderedImage = image
                });
            }

            var combined = new OcrResult
            {
                ImageWidth = primaryWidth,
                ImageHeight = primaryHeight,
                Elapsed = totalElapsed,
                Lines = combinedLines,
                Regions = regionResults,
                LogicalFields = []
            };

            sourceTab.OcrResult = combined;
            sourceTab.LogicalFields = [];
            sourceTab.TemplateSaved = false;

            if (ReferenceEquals(sourceTab, _activeTab))
            {
                _ocrResult = combined;
                _logicalFields.Clear();
                RestoreOcrUiFromCurrentState();
                SetStatus(combined.Lines.Count == 0
                    ? "OCR 完成：0 行"
                    : $"OCR 完成：{combined.Lines.Count} 行 / {regionResults.Count} 区域");
            }
        }
        catch (OperationCanceledException)
        {
            if (ReferenceEquals(sourceTab, _activeTab)) SetStatus("OCR 已取消", false);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Background OCR failed for '{sourceTab.DisplayName}'.", ex);
            sourceTab.HasBackgroundError = true;
            sourceTab.BackgroundErrorMessage = ex.Message;
            if (ReferenceEquals(sourceTab, _activeTab))
            {
                SetStatus("OCR 失败", true);
                MessageBox.Show(this,
                    $"OCR 没有完成。\n\n{ex.Message}\n\n详细信息已写入 logs 目录。",
                    "OCR 失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            if (gateEntered) _ocrGate.Release();
            _tabOcrOperations.Remove(sourceTab.Id);
            cts.Dispose();
            SetTabBusy(sourceTab, false, string.Empty);
            if (ReferenceEquals(sourceTab, _activeTab))
            {
                RestoreOcrUiFromCurrentState();
                UpdatePageUi();
            }
        }
    }

    private void SetTabBusy(PdfWorkspaceTab tab, bool busy, string message)
    {
        tab.IsBusy = busy;
        tab.BusyMessage = busy ? message : string.Empty;
        ModelFolderButton.IsEnabled = !_busy && !_tabs.Any(item => item.IsBusy);
        if (!ReferenceEquals(tab, _activeTab)) return;
        ApplyBusyUi();
        if (busy) SetStatus(message, false);
    }

    private async void SaveTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null || _selections.Count == 0 || _ocrResult is null || _ocrResult.Lines.Count == 0) return;
        if (!TryGetDpi(out var dpi)) return;

        await RunBusyAsync("正在保存多区域模板、JSON 和逐行截图…", async token =>
        {
            var pageSize = _document.PageSizes[_pageIndex];
            var regionData = new List<TemplateRegionData>();

            foreach (var regionResult in _ocrResult.Regions.OrderBy(x => x.Index))
            {
                var selection = regionResult.Selection;
                var pdfBounds = CoordinateTransform.ToPdfBounds(selection, pageSize);
                var imageBytes = regionResult.RenderedImage?.PngBytes;
                if (imageBytes is null || imageBytes.Length == 0)
                {
                    var rendered = await RenderSelectionAsync(selection, dpi, token);
                    imageBytes = rendered.PngBytes;
                }

                regionData.Add(new TemplateRegionData
                {
                    Index = regionResult.Index,
                    Name = regionResult.Name,
                    Role = regionResult.Role,
                    Region = new TemplateRegion
                    {
                        XPoints = pdfBounds.X,
                        YPoints = pdfBounds.Y,
                        WidthPoints = pdfBounds.Width,
                        HeightPoints = pdfBounds.Height,
                        NormalizedX = selection.NormalizedX,
                        NormalizedY = selection.NormalizedY,
                        NormalizedWidth = selection.NormalizedWidth,
                        NormalizedHeight = selection.NormalizedHeight
                    },
                    Lines = regionResult.Lines,
                    ImagePngBytes = imageBytes
                });
            }

            var primary = regionData.First();
            var data = new TemplateData
            {
                Version = "2.1",
                SourcePdf = Path.GetFileName(_document.Path),
                SourcePdfPath = _document.Path,
                Page = _pageIndex + 1,
                Dpi = dpi,
                PdfPage = new PdfPageInfo
                {
                    WidthPoints = pageSize.Width,
                    HeightPoints = pageSize.Height
                },
                Region = primary.Region,
                Image = "roi.png",
                Lines = primary.Lines,
                Regions = regionData,
                AllLines = _ocrResult.Lines,
                LogicalFields = _logicalFields.Select(CloneLogicalField).ToList()
            };

            var directory = await _templateSaveService.SaveAsync(data, token);
            if (_activeTab is not null) _activeTab.TemplateSaved = true;
            Dispatcher.Invoke(() =>
            {
                SetStatus("多区域模板已保存");
                var result = MessageBox.Show(this,
                    $"完整模板包已保存。\n\n模板目录：\n{directory}\n\n内容：\n• roi.png：区域 1 定位模板（兼容旧版检测软件）\n• regions\\：所有 ROI 高清图\n• result.json：regions + allLines + logicalFields 结构化数据\n• lines\\：全部逐行文字截图\n\n区域 1 用于实拍定位；Ctrl 追加的区域只补充标准参考文字。\n\n是否立即打开这个模板目录？",
                    "模板保存完成", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (result == MessageBoxResult.Yes) OpenFolder(directory);
            });
        });
    }

    private async void ChooseModelFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_tabs.Any(tab => tab.IsBusy))
        {
            MessageBox.Show(this, "当前仍有 OCR 任务在后台运行或排队。为避免运行中的 ONNX 会话被替换，请等待这些任务完成后再切换模型目录。",
                "暂不能切换模型", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new OpenFolderDialog
        {
            Title = "选择同时包含 PP-OCRv6 Det + Rec 的模型根目录",
            Multiselect = false,
            FolderName = _preferences.PreferredModelRoot ?? string.Empty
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
        if (!string.IsNullOrWhiteSpace(preferredRoot))
            _preferences.RememberModelRoot(preferredRoot);

        var label = $"PP-OCRv6 Ready · {Path.GetFileName(Path.GetDirectoryName(bundle.DetectionModelPath))}";
        SetModelBadge(label, false, true);
        ModelBadge.ToolTip = $"Det: {bundle.DetectionModelPath}\nRec: {bundle.RecognitionModelPath}\nDict: {bundle.DictionaryPath ?? "embedded in config"}";
        return true;
    }

    private Task<RenderedImage> RenderSelectionAsync(SelectionRegion selection, int dpi, CancellationToken token)
    {
        var document = _document ?? throw new InvalidOperationException("请先打开 PDF。");
        return RenderSelectionAsync(document, _pageIndex, selection, dpi, token);
    }

    private Task<RenderedImage> RenderSelectionAsync(PdfDocumentInfo document, int pageIndex, SelectionRegion selection, int dpi, CancellationToken token)
    {
        var safePageIndex = Math.Clamp(pageIndex, 0, Math.Max(0, document.PageSizes.Count - 1));
        var bounds = CoordinateTransform.ToPdfBounds(selection, document.PageSizes[safePageIndex]);
        return _pdfRenderService.RenderRegionAsync(document.Path, safePageIndex, bounds, dpi, token);
    }

    private bool TryValidateRegion(out int dpi)
    {
        dpi = 600;
        if (_document is null)
        {
            MessageBox.Show(this, "请先打开 PDF。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        if (_selections.Count == 0)
        {
            MessageBox.Show(this, "请先在 PDF 页面中拖动鼠标框选模板区域。\n\n普通左键：建立区域 1（定位模板）\nCtrl + 左键：追加参考文字区域", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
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

        _ocrResult = null;
        _logicalFields.Clear();
        if (_activeTab is not null)
        {
            _activeTab.OcrResult = null;
            _activeTab.LogicalFields = [];
            _activeTab.TemplateSaved = false;
        }
        if (OcrList is not null) OcrList.ItemsSource = null;
        if (CopyAllButton is not null) CopyAllButton.IsEnabled = false;
        if (MergeFieldButton is not null) MergeFieldButton.IsEnabled = false;
        if (UnmergeFieldButton is not null) UnmergeFieldButton.IsEnabled = false;
        if (SaveTemplateButton is not null) SaveTemplateButton.IsEnabled = false;
    }

    private void OcrList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = OcrList.SelectedItems.Cast<OcrLine>().OrderBy(x => x.Index).ToList();
        if (selected.Count == 1 && selected[0].PageNormalizedPolygon.Count >= 3)
            PdfViewer.SetHighlight(selected[0].PageNormalizedPolygon);
        else
            PdfViewer.ClearHighlight();

        var activeBusy = _busy || _activeTab?.IsBusy == true;
        MergeFieldButton.IsEnabled = !activeBusy && selected.Count >= 2;
        UnmergeFieldButton.IsEnabled = !activeBusy && selected.Any(x => !string.IsNullOrWhiteSpace(x.LogicalFieldId));
    }

    private void MergeField_Click(object sender, RoutedEventArgs e)
    {
        if (_ocrResult is null) return;
        var selected = OcrList.SelectedItems.Cast<OcrLine>().OrderBy(x => x.Index).ToList();
        if (selected.Count < 2) return;

        var regionIndexes = selected.Select(x => x.RegionIndex).Distinct().ToList();
        if (regionIndexes.Count > 1)
        {
            MessageBox.Show(this, "逻辑字段应由同一个 ROI 区域内的 OCR 行组成。请只选择同一区域中的文字行。", "无法合并", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var defaultText = string.Concat(selected.Select(x => x.EffectiveText.Trim()));
        var dialog = new LogicalFieldDialog(defaultText) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        // Remove any old groups touching the selected lines, then create one new field.
        var oldIds = selected.Select(x => x.LogicalFieldId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToHashSet();
        _logicalFields.RemoveAll(field => oldIds.Contains(field.Id));
        foreach (var line in _ocrResult.Lines.Where(x => oldIds.Contains(x.LogicalFieldId)))
        {
            line.LogicalFieldId = string.Empty;
            line.LogicalFieldText = string.Empty;
        }

        var field = new LogicalField
        {
            Text = dialog.FieldText,
            RegionIndex = selected[0].RegionIndex,
            SourceLineIndexes = selected.Select(x => x.Index).ToList(),
            SourceTexts = selected.Select(x => x.Text).ToList()
        };
        _logicalFields.Add(field);
        foreach (var line in selected)
        {
            line.LogicalFieldId = field.Id;
            line.LogicalFieldText = field.Text;
        }
        _ocrResult.LogicalFields.Clear();
        _ocrResult.LogicalFields.AddRange(_logicalFields.Select(CloneLogicalField));
        if (_activeTab is not null)
        {
            _activeTab.LogicalFields = _logicalFields.Select(CloneLogicalField).ToList();
            _activeTab.TemplateSaved = false;
        }
        OcrList.Items.Refresh();
        SetStatus($"已合并逻辑字段：{field.Text}");
    }

    private void UnmergeField_Click(object sender, RoutedEventArgs e)
    {
        if (_ocrResult is null) return;
        var ids = OcrList.SelectedItems.Cast<OcrLine>()
            .Select(x => x.LogicalFieldId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToHashSet();
        if (ids.Count == 0) return;

        _logicalFields.RemoveAll(field => ids.Contains(field.Id));
        foreach (var line in _ocrResult.Lines.Where(x => ids.Contains(x.LogicalFieldId)))
        {
            line.LogicalFieldId = string.Empty;
            line.LogicalFieldText = string.Empty;
        }
        _ocrResult.LogicalFields.Clear();
        _ocrResult.LogicalFields.AddRange(_logicalFields.Select(CloneLogicalField));
        if (_activeTab is not null)
        {
            _activeTab.LogicalFields = _logicalFields.Select(CloneLogicalField).ToList();
            _activeTab.TemplateSaved = false;
        }
        OcrList.Items.Refresh();
        UnmergeFieldButton.IsEnabled = false;
        SetStatus("已取消逻辑字段合并");
    }

    private void EditOcrLine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: OcrLine line }) return;
        var dialog = new TextCorrectionDialog(line.Text, line.EffectiveText) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        line.StandardText = dialog.StandardText;
        if (_activeTab is not null) _activeTab.TemplateSaved = false;
        OcrList.Items.Refresh();
        SetStatus(line.IsTextCorrected
            ? $"第 {line.Index:000} 行已校对：{line.Text} → {line.StandardText}"
            : $"第 {line.Index:000} 行标准文字已恢复 OCR 原文");
        e.Handled = true;
    }

    private void CopyOcrLine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: OcrLine line } || string.IsNullOrWhiteSpace(line.EffectiveText)) return;
        CopyTextToClipboard(line.EffectiveText, $"已复制第 {line.Index:000} 行标准文字");
        e.Handled = true;
    }

    private void CopyAllOcr_Click(object sender, RoutedEventArgs e)
    {
        if (_ocrResult is not { Lines.Count: > 0 }) return;
        var text = string.Join(Environment.NewLine,
            _ocrResult.Lines.Select(line => line.EffectiveText).Where(value => !string.IsNullOrWhiteSpace(value)));
        if (string.IsNullOrWhiteSpace(text)) return;
        CopyTextToClipboard(text, $"已复制全部标准文字（{_ocrResult.Lines.Count} 行）");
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

    private static LogicalField CloneLogicalField(LogicalField field) => new()
    {
        Id = field.Id,
        Text = field.Text,
        Source = field.Source,
        RegionIndex = field.RegionIndex,
        SourceLineIndexes = field.SourceLineIndexes.ToList(),
        SourceTexts = field.SourceTexts.ToList()
    };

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
        _selections.Clear();
        _selection = null;
        _logicalFields.Clear();
        _ocrResult = null;

        if (_activeTab is not null)
        {
            _activeTab.Selections = [];
            _activeTab.LogicalFields = [];
            _activeTab.OcrResult = null;
            _activeTab.TemplateSaved = false;
            _activeTab.HasViewState = false;
        }

        _restoringWorkspace = true;
        try
        {
            PdfViewer.ClearSelections(notify: false);
            PdfViewer.ClearHighlight();
        }
        finally
        {
            _restoringWorkspace = false;
        }

        OcrList.ItemsSource = null;
        CopyAllButton.IsEnabled = false;
        MergeFieldButton.IsEnabled = false;
        UnmergeFieldButton.IsEnabled = false;
        OcrCountText.Text = "0 行";
        OcrSummaryText.Text = "左键框选主标签；Ctrl+左键可追加参考文字区域";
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
        UpdateRoiInfo();
        if (_ocrResult is { Lines.Count: > 0 })
        {
            OcrList.ItemsSource = _ocrResult.Lines;
            OcrCountText.Text = $"{_ocrResult.Lines.Count} 行";
            OcrSummaryText.Text = $"PP-OCRv6 结果已恢复 · {_selections.Count} 个区域 · {_logicalFields.Count} 个逻辑字段";
            OcrTimeText.Text = $"{_ocrResult.Elapsed.TotalSeconds:F2} s";
            var activeBusy = _busy || _activeTab?.IsBusy == true;
            CopyAllButton.IsEnabled = !activeBusy;
            SaveTemplateButton.IsEnabled = !activeBusy;
        }
        else
        {
            OcrList.ItemsSource = null;
            OcrCountText.Text = "0 行";
            OcrSummaryText.Text = _selections.Count > 0
                ? $"已选择 {_selections.Count} 个区域，可导出或运行 OCR"
                : "左键框选主标签；Ctrl+左键可追加参考文字区域";
            OcrTimeText.Text = string.Empty;
            CopyAllButton.IsEnabled = false;
            SaveTemplateButton.IsEnabled = false;
        }

        MergeFieldButton.IsEnabled = false;
        UnmergeFieldButton.IsEnabled = false;
        var interactionBusy = _busy || _activeTab?.IsBusy == true;
        ExportButton.IsEnabled = !interactionBusy && _document is not null && _selections.Count > 0;
        OcrButton.IsEnabled = !interactionBusy && _document is not null && _selections.Count > 0;
    }

    private void UpdatePageUi()
    {
        var count = _document?.PageCount ?? 0;
        var page = count == 0 ? 0 : _pageIndex + 1;
        PageCounterText.Text = $"{page} / {count}";
        PageStatusText.Text = $"Page {page}/{count}";
        var interactionBusy = _busy || _activeTab?.IsBusy == true;
        PreviousPageButton.IsEnabled = !interactionBusy && _document is not null && _pageIndex > 0;
        NextPageButton.IsEnabled = !interactionBusy && _document is not null && _pageIndex < count - 1;
    }

    private void UpdateTabCount()
    {
        if (TabCountText is null) return;
        TabCountText.Text = $"{_tabs.Count} 个 PDF";
    }


    private void ClearWorkspace()
    {
        _activeTab = null;
        _document = null;
        _pageIndex = 0;
        _selections.Clear();
        _selection = null;
        _logicalFields.Clear();
        _ocrResult = null;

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
        MergeFieldButton.IsEnabled = false;
        UnmergeFieldButton.IsEnabled = false;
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
        }
    }

    private void SetBusyUi(bool busy, string message)
    {
        _globalBusyMessage = busy ? message : string.Empty;
        ApplyBusyUi();
    }

    private void ApplyBusyUi()
    {
        var tabBusy = _activeTab?.IsBusy == true;
        var effectiveBusy = _busy || tabBusy;
        BusyOverlay.Visibility = effectiveBusy ? Visibility.Visible : Visibility.Collapsed;
        BusyText.Text = _busy ? _globalBusyMessage : (_activeTab?.BusyMessage ?? string.Empty);
        PdfViewer.IsEnabled = !effectiveBusy;
        ToolbarGrid.IsEnabled = !effectiveBusy;

        // A background OCR job only locks its own tab. The top tab strip remains usable,
        // so the user can continue preparing or reviewing another PDF while OCR runs.
        PdfTabs.IsEnabled = !_busy;
        OpenPdfButton.IsEnabled = !_busy;
        ModelFolderButton.IsEnabled = !_busy && !_tabs.Any(tab => tab.IsBusy);
        ExportButton.IsEnabled = !effectiveBusy && _document is not null && _selections.Count > 0;
        OcrButton.IsEnabled = !effectiveBusy && _document is not null && _selections.Count > 0;
        CopyAllButton.IsEnabled = !effectiveBusy && _ocrResult is { Lines.Count: > 0 };
        MergeFieldButton.IsEnabled = !effectiveBusy && OcrList.SelectedItems.Count >= 2;
        UnmergeFieldButton.IsEnabled = !effectiveBusy && OcrList.SelectedItems.Cast<OcrLine>().Any(x => !string.IsNullOrWhiteSpace(x.LogicalFieldId));
        SaveTemplateButton.IsEnabled = !effectiveBusy && _ocrResult is { Lines.Count: > 0 };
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
            foreach (var cts in _tabOcrOperations.Values) cts.Cancel();
            if (_tabOcrOperations.Count == 0) _ocrService?.Dispose();
        }
        catch
        {
            // Closing must remain best effort.
        }
    }
}
