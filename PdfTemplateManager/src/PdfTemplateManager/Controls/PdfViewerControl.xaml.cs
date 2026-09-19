using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using PdfTemplateManager.Models;

namespace PdfTemplateManager.Controls;

public partial class PdfViewerControl : UserControl
{
    private const double MinZoom = 0.10;
    private const double MaxZoom = 8.0;
    private readonly List<SelectionRegion> _selections = [];
    private double _zoom = 1.0;
    private bool _selecting;
    private bool _appendSelection;
    private Point _selectionStart;
    private bool _panning;
    private Point _panStart;
    private double _panHorizontalOffset;
    private double _panVerticalOffset;

    public PdfViewerControl()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (PdfImage.Source is not null) FitToView(); };
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewKeyUp += (_, _) => UpdateCursor();
    }

    public event Action<IReadOnlyList<SelectionRegion>>? SelectionsChanged;
    public event Action<double>? ZoomChanged;

    public int ImagePixelWidth { get; private set; }
    public int ImagePixelHeight { get; private set; }
    public double Zoom => _zoom;
    public IReadOnlyList<SelectionRegion> Selections => _selections;

    public void SetImage(BitmapSource source, bool autoFit = true)
    {
        PdfImage.Source = source;
        ImagePixelWidth = source.PixelWidth;
        ImagePixelHeight = source.PixelHeight;
        DocumentHost.Width = Math.Max(1, source.PixelWidth);
        DocumentHost.Height = Math.Max(1, source.PixelHeight);
        Overlay.Width = DocumentHost.Width;
        Overlay.Height = DocumentHost.Height;
        RoiLayer.Width = DocumentHost.Width;
        RoiLayer.Height = DocumentHost.Height;
        PdfImage.Width = DocumentHost.Width;
        PdfImage.Height = DocumentHost.Height;
        ClearSelections(notify: false);
        ClearHighlight();
        if (autoFit)
            Dispatcher.BeginInvoke(new Action(FitToView), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void ClearImage()
    {
        PdfImage.Source = null;
        ImagePixelWidth = 0;
        ImagePixelHeight = 0;
        DocumentHost.Width = 1;
        DocumentHost.Height = 1;
        ClearSelections(notify: false);
        ClearHighlight();
    }

    public void ZoomIn() => SetZoom(_zoom * 1.20, null);
    public void ZoomOut() => SetZoom(_zoom / 1.20, null);
    public void ResetZoom() => SetZoom(1.0, null);
    public void RestoreZoom(double zoom) => SetZoom(Math.Clamp(zoom, MinZoom, MaxZoom), null);

    public void RestoreSelections(IEnumerable<SelectionRegion>? selections, bool notify = false)
    {
        _selections.Clear();
        if (selections is not null)
            _selections.AddRange(selections.Where(x => x.IsValid));
        DraftRectangle.Visibility = Visibility.Collapsed;
        RenderCommittedRegions();
        if (notify) NotifySelectionsChanged();
    }

    public void RestoreSelection(SelectionRegion? selection, bool notify = false)
        => RestoreSelections(selection is null ? [] : [selection], notify);

    public IReadOnlyList<SelectionRegion> GetSelections() => _selections.ToList();
    public SelectionRegion? GetSelection() => _selections.FirstOrDefault();

    public void ClearSelections(bool notify = true)
    {
        _selecting = false;
        _selections.Clear();
        DraftRectangle.Visibility = Visibility.Collapsed;
        RenderCommittedRegions();
        if (notify) NotifySelectionsChanged();
    }

    public void ClearSelection() => ClearSelections();

    public void DeleteLastSelection()
    {
        if (_selections.Count == 0) return;
        _selections.RemoveAt(_selections.Count - 1);
        RenderCommittedRegions();
        NotifySelectionsChanged();
    }

    public void FitToView()
    {
        if (ImagePixelWidth <= 0 || ImagePixelHeight <= 0 || Scroller.ViewportWidth <= 0 || Scroller.ViewportHeight <= 0)
            return;

        var availableWidth = Math.Max(80, Scroller.ViewportWidth - 64);
        var availableHeight = Math.Max(80, Scroller.ViewportHeight - 64);
        var zoom = Math.Min(availableWidth / ImagePixelWidth, availableHeight / ImagePixelHeight);
        SetZoom(Math.Clamp(zoom, MinZoom, MaxZoom), null);
        Scroller.ScrollToHorizontalOffset(0);
        Scroller.ScrollToVerticalOffset(0);
    }

    public void SetHighlight(IReadOnlyList<NormalizedPoint>? polygon)
    {
        if (polygon is null || polygon.Count < 3 || ImagePixelWidth <= 0 || ImagePixelHeight <= 0)
        {
            ClearHighlight();
            return;
        }

        HighlightPolygon.Points = new PointCollection(polygon.Select(p => new Point(
            Math.Clamp(p.X, 0, 1) * ImagePixelWidth,
            Math.Clamp(p.Y, 0, 1) * ImagePixelHeight)));
        HighlightPolygon.Visibility = Visibility.Visible;
    }

    public void ClearHighlight()
    {
        HighlightPolygon.Points = new PointCollection();
        HighlightPolygon.Visibility = Visibility.Collapsed;
    }

    private void Scroller_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (PdfImage.Source is null) return;
        var factor = e.Delta > 0 ? 1.12 : 1 / 1.12;
        SetZoom(_zoom * factor, e.GetPosition(Scroller));
        e.Handled = true;
    }

    private void SetZoom(double value, Point? anchor)
    {
        value = Math.Clamp(value, MinZoom, MaxZoom);
        if (Math.Abs(value - _zoom) < 0.0001) return;

        var old = _zoom;
        var oldH = Scroller.HorizontalOffset;
        var oldV = Scroller.VerticalOffset;
        var anchorPoint = anchor ?? new Point(Scroller.ViewportWidth / 2, Scroller.ViewportHeight / 2);

        _zoom = value;
        ZoomTransform.ScaleX = value;
        ZoomTransform.ScaleY = value;
        ZoomChanged?.Invoke(value);

        var factor = value / old;
        Dispatcher.BeginInvoke(() =>
        {
            Scroller.ScrollToHorizontalOffset((oldH + anchorPoint.X) * factor - anchorPoint.X);
            Scroller.ScrollToVerticalOffset((oldV + anchorPoint.Y) * factor - anchorPoint.Y);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void DocumentHost_OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (PdfImage.Source is null) return;
        CrosshairHorizontal.Visibility = Visibility.Visible;
        CrosshairVertical.Visibility = Visibility.Visible;
        Focus();
    }

    private void DocumentHost_OnMouseLeave(object sender, MouseEventArgs e)
    {
        CrosshairHorizontal.Visibility = Visibility.Collapsed;
        CrosshairVertical.Visibility = Visibility.Collapsed;
    }

    private void DocumentHost_OnMouseMove(object sender, MouseEventArgs e)
    {
        if (PdfImage.Source is null) return;
        var p = ClampToDocument(e.GetPosition(DocumentHost));
        CrosshairHorizontal.X1 = 0;
        CrosshairHorizontal.X2 = DocumentHost.Width;
        CrosshairHorizontal.Y1 = CrosshairHorizontal.Y2 = p.Y;
        CrosshairVertical.Y1 = 0;
        CrosshairVertical.Y2 = DocumentHost.Height;
        CrosshairVertical.X1 = CrosshairVertical.X2 = p.X;

        if (_selecting && e.LeftButton == MouseButtonState.Pressed)
            UpdateDraft(_selectionStart, p);

        if (_panning && (e.MiddleButton == MouseButtonState.Pressed || e.LeftButton == MouseButtonState.Pressed))
        {
            var current = e.GetPosition(Scroller);
            var dx = current.X - _panStart.X;
            var dy = current.Y - _panStart.Y;
            Scroller.ScrollToHorizontalOffset(_panHorizontalOffset - dx);
            Scroller.ScrollToVerticalOffset(_panVerticalOffset - dy);
        }
    }

    private void DocumentHost_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (PdfImage.Source is null) return;
        Focus();

        if (Keyboard.IsKeyDown(Key.Space))
        {
            BeginPan(e.GetPosition(Scroller));
            DocumentHost.CaptureMouse();
            e.Handled = true;
            return;
        }

        _appendSelection = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (!_appendSelection)
        {
            _selections.Clear();
            RenderCommittedRegions();
        }

        _selecting = true;
        _selectionStart = ClampToDocument(e.GetPosition(DocumentHost));
        UpdateDraft(_selectionStart, _selectionStart);
        DocumentHost.CaptureMouse();
        e.Handled = true;
    }

    private void DocumentHost_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_panning)
        {
            EndPan();
            e.Handled = true;
            return;
        }

        if (!_selecting) return;
        _selecting = false;
        DocumentHost.ReleaseMouseCapture();
        var selection = GetDraftSelection();
        DraftRectangle.Visibility = Visibility.Collapsed;
        if (selection is { IsValid: true } && selection.Width >= 4 && selection.Height >= 4)
        {
            _selections.Add(selection);
            RenderCommittedRegions();
            NotifySelectionsChanged();
        }
        else if (!_appendSelection)
        {
            RenderCommittedRegions();
            NotifySelectionsChanged();
        }
        e.Handled = true;
    }

    private void DocumentHost_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || PdfImage.Source is null) return;
        Focus();
        BeginPan(e.GetPosition(Scroller));
        DocumentHost.CaptureMouse();
        e.Handled = true;
    }

    private void DocumentHost_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || !_panning) return;
        EndPan();
        e.Handled = true;
    }

    private void DocumentHost_OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_selecting && Mouse.LeftButton != MouseButtonState.Pressed)
        {
            _selecting = false;
            DraftRectangle.Visibility = Visibility.Collapsed;
        }
        if (_panning && Mouse.MiddleButton != MouseButtonState.Pressed && Mouse.LeftButton != MouseButtonState.Pressed)
            _panning = false;
        UpdateCursor();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && !_selecting && !_panning)
        {
            DeleteLastSelection();
            e.Handled = true;
        }
        UpdateCursor();
    }

    private void BeginPan(Point position)
    {
        _panning = true;
        _panStart = position;
        _panHorizontalOffset = Scroller.HorizontalOffset;
        _panVerticalOffset = Scroller.VerticalOffset;
        Cursor = Cursors.Hand;
    }

    private void EndPan()
    {
        _panning = false;
        DocumentHost.ReleaseMouseCapture();
        UpdateCursor();
    }

    private void UpdateCursor()
    {
        Cursor = Keyboard.IsKeyDown(Key.Space) ? Cursors.Hand : Cursors.Cross;
    }

    private void UpdateDraft(Point start, Point current)
    {
        var x = Math.Min(start.X, current.X);
        var y = Math.Min(start.Y, current.Y);
        var width = Math.Abs(current.X - start.X);
        var height = Math.Abs(current.Y - start.Y);
        Canvas.SetLeft(DraftRectangle, x);
        Canvas.SetTop(DraftRectangle, y);
        DraftRectangle.Width = width;
        DraftRectangle.Height = height;
        DraftRectangle.Stroke = _appendSelection
            ? new SolidColorBrush(Color.FromRgb(245, 158, 11))
            : (Brush)FindResource("RoiBrush");
        DraftRectangle.Fill = _appendSelection
            ? new SolidColorBrush(Color.FromArgb(24, 245, 158, 11))
            : (Brush)FindResource("RoiFillBrush");
        DraftRectangle.Visibility = Visibility.Visible;
    }

    private SelectionRegion? GetDraftSelection()
    {
        if (DraftRectangle.Visibility != Visibility.Visible || ImagePixelWidth <= 0 || ImagePixelHeight <= 0)
            return null;

        var x = Canvas.GetLeft(DraftRectangle);
        var y = Canvas.GetTop(DraftRectangle);
        var width = DraftRectangle.Width;
        var height = DraftRectangle.Height;
        if (double.IsNaN(x) || double.IsNaN(y) || width < 2 || height < 2) return null;

        return new SelectionRegion(
            x, y, width, height,
            x / ImagePixelWidth,
            y / ImagePixelHeight,
            width / ImagePixelWidth,
            height / ImagePixelHeight);
    }

    private void RenderCommittedRegions()
    {
        RoiLayer.Children.Clear();
        if (ImagePixelWidth <= 0 || ImagePixelHeight <= 0) return;

        for (var i = 0; i < _selections.Count; i++)
        {
            var selection = _selections[i];
            var x = Math.Clamp(selection.NormalizedX, 0, 1) * ImagePixelWidth;
            var y = Math.Clamp(selection.NormalizedY, 0, 1) * ImagePixelHeight;
            var width = Math.Clamp(selection.NormalizedWidth, 0, 1 - Math.Clamp(selection.NormalizedX, 0, 1)) * ImagePixelWidth;
            var height = Math.Clamp(selection.NormalizedHeight, 0, 1 - Math.Clamp(selection.NormalizedY, 0, 1)) * ImagePixelHeight;
            if (width < 2 || height < 2) continue;

            var isPrimary = i == 0;
            var color = isPrimary ? Color.FromRgb(37, 99, 235) : Color.FromRgb(245, 158, 11);
            var rectangle = new Rectangle
            {
                Width = width,
                Height = height,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 2.2,
                Fill = new SolidColorBrush(Color.FromArgb(22, color.R, color.G, color.B)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(rectangle, x);
            Canvas.SetTop(rectangle, y);
            RoiLayer.Children.Add(rectangle);

            var label = new Border
            {
                Background = new SolidColorBrush(color),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 3, 7, 3),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = isPrimary ? $"区域 {i + 1} · 定位模板" : $"区域 {i + 1} · 参考文字",
                    Foreground = Brushes.White,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold
                }
            };
            Canvas.SetLeft(label, x + 4);
            Canvas.SetTop(label, Math.Max(0, y + 4));
            RoiLayer.Children.Add(label);
        }
    }

    private void NotifySelectionsChanged()
        => SelectionsChanged?.Invoke(_selections.ToList());

    private Point ClampToDocument(Point p)
        => new(
            Math.Clamp(p.X, 0, Math.Max(0, DocumentHost.Width)),
            Math.Clamp(p.Y, 0, Math.Max(0, DocumentHost.Height)));
}
