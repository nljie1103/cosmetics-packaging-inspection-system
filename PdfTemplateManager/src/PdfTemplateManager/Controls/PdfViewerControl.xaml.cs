using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfTemplateManager.Models;

namespace PdfTemplateManager.Controls;

public partial class PdfViewerControl : UserControl
{
    private const double MinZoom = 0.10;
    private const double MaxZoom = 8.0;
    private double _zoom = 1.0;
    private bool _selecting;
    private Point _selectionStart;
    private bool _panning;
    private Point _panStart;
    private double _panHorizontalOffset;
    private double _panVerticalOffset;

    public PdfViewerControl()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (PdfImage.Source is not null) FitToView(); };
        PreviewKeyDown += (_, _) => UpdateCursor();
        PreviewKeyUp += (_, _) => UpdateCursor();
    }

    public event Action<SelectionRegion?>? SelectionChanged;
    public event Action<double>? ZoomChanged;

    public int ImagePixelWidth { get; private set; }
    public int ImagePixelHeight { get; private set; }
    public double Zoom => _zoom;

    public void SetImage(BitmapSource source, bool autoFit = true)
    {
        PdfImage.Source = source;
        ImagePixelWidth = source.PixelWidth;
        ImagePixelHeight = source.PixelHeight;
        DocumentHost.Width = Math.Max(1, source.PixelWidth);
        DocumentHost.Height = Math.Max(1, source.PixelHeight);
        Overlay.Width = DocumentHost.Width;
        Overlay.Height = DocumentHost.Height;
        PdfImage.Width = DocumentHost.Width;
        PdfImage.Height = DocumentHost.Height;
        ClearSelection();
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
        ClearSelection();
        ClearHighlight();
    }

    public void ZoomIn() => SetZoom(_zoom * 1.20, null);
    public void ZoomOut() => SetZoom(_zoom / 1.20, null);
    public void ResetZoom() => SetZoom(1.0, null);
    public void RestoreZoom(double zoom) => SetZoom(Math.Clamp(zoom, MinZoom, MaxZoom), null);

    public void RestoreSelection(SelectionRegion? selection, bool notify = false)
    {
        _selecting = false;
        if (selection is null || ImagePixelWidth <= 0 || ImagePixelHeight <= 0)
        {
            RoiRectangle.Visibility = Visibility.Collapsed;
            if (notify) SelectionChanged?.Invoke(null);
            return;
        }

        var x = Math.Clamp(selection.NormalizedX, 0, 1) * ImagePixelWidth;
        var y = Math.Clamp(selection.NormalizedY, 0, 1) * ImagePixelHeight;
        var width = Math.Clamp(selection.NormalizedWidth, 0, 1 - Math.Clamp(selection.NormalizedX, 0, 1)) * ImagePixelWidth;
        var height = Math.Clamp(selection.NormalizedHeight, 0, 1 - Math.Clamp(selection.NormalizedY, 0, 1)) * ImagePixelHeight;

        Canvas.SetLeft(RoiRectangle, x);
        Canvas.SetTop(RoiRectangle, y);
        RoiRectangle.Width = width;
        RoiRectangle.Height = height;
        RoiRectangle.Visibility = width >= 2 && height >= 2 ? Visibility.Visible : Visibility.Collapsed;

        if (notify) SelectionChanged?.Invoke(GetSelection());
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

    public SelectionRegion? GetSelection()
    {
        if (RoiRectangle.Visibility != Visibility.Visible || ImagePixelWidth <= 0 || ImagePixelHeight <= 0)
            return null;

        var x = Canvas.GetLeft(RoiRectangle);
        var y = Canvas.GetTop(RoiRectangle);
        var width = RoiRectangle.Width;
        var height = RoiRectangle.Height;
        if (double.IsNaN(x) || double.IsNaN(y) || width < 2 || height < 2) return null;

        return new SelectionRegion(
            x, y, width, height,
            x / ImagePixelWidth,
            y / ImagePixelHeight,
            width / ImagePixelWidth,
            height / ImagePixelHeight);
    }

    public void ClearSelection()
    {
        _selecting = false;
        RoiRectangle.Visibility = Visibility.Collapsed;
        SelectionChanged?.Invoke(null);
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
            UpdateSelection(_selectionStart, p);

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

        _selecting = true;
        _selectionStart = ClampToDocument(e.GetPosition(DocumentHost));
        UpdateSelection(_selectionStart, _selectionStart);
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
        var selection = GetSelection();
        if (selection is null || selection.Width < 4 || selection.Height < 4)
        {
            ClearSelection();
        }
        else
        {
            SelectionChanged?.Invoke(selection);
        }
        e.Handled = true;
    }

    private void DocumentHost_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        // WPF exposes MouseDown/MouseUp for the middle button; there are no
        // MouseMiddleButtonDown/MouseMiddleButtonUp XAML routed events.
        // Keep the dedicated left-button handlers for ROI selection and react
        // only to the middle button here for canvas panning.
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
            _selecting = false;
        if (_panning && Mouse.MiddleButton != MouseButtonState.Pressed && Mouse.LeftButton != MouseButtonState.Pressed)
            _panning = false;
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

    private void UpdateSelection(Point start, Point current)
    {
        var x = Math.Min(start.X, current.X);
        var y = Math.Min(start.Y, current.Y);
        var width = Math.Abs(current.X - start.X);
        var height = Math.Abs(current.Y - start.Y);
        Canvas.SetLeft(RoiRectangle, x);
        Canvas.SetTop(RoiRectangle, y);
        RoiRectangle.Width = width;
        RoiRectangle.Height = height;
        RoiRectangle.Visibility = Visibility.Visible;
    }

    private Point ClampToDocument(Point p)
        => new(
            Math.Clamp(p.X, 0, Math.Max(0, DocumentHost.Width)),
            Math.Clamp(p.Y, 0, Math.Max(0, DocumentHost.Height)));
}
