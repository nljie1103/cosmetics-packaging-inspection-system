using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using PackagingPrintInspector.Models;

namespace PackagingPrintInspector.Controls;

public partial class ImageViewerControl : UserControl
{
    private const double MinZoom = 0.08;
    private const double MaxZoom = 8.0;
    private double _zoom = 1.0;
    private bool _panning;
    private Point _panStart;
    private double _panH;
    private double _panV;
    private int _sourceWidth;
    private int _sourceHeight;

    public ImageViewerControl()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (PreviewImage.Source is not null) FitToView(); };
    }

    public double Zoom => _zoom;
    public event Action<double>? ZoomChanged;

    public void SetImage(BitmapSource source, int originalWidth, int originalHeight, bool autoFit = true)
    {
        PreviewImage.Source = source;
        _sourceWidth = Math.Max(1, originalWidth);
        _sourceHeight = Math.Max(1, originalHeight);
        ImageHost.Width = Math.Max(1, source.PixelWidth);
        ImageHost.Height = Math.Max(1, source.PixelHeight);
        PreviewImage.Width = ImageHost.Width;
        PreviewImage.Height = ImageHost.Height;
        Overlay.Width = ImageHost.Width;
        Overlay.Height = ImageHost.Height;
        ClearOverlays();
        if (autoFit) Dispatcher.BeginInvoke(new Action(FitToView), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void ClearImage()
    {
        PreviewImage.Source = null;
        _sourceWidth = _sourceHeight = 0;
        ImageHost.Width = ImageHost.Height = 1;
        ClearOverlays();
    }

    public void FitToView()
    {
        if (PreviewImage.Source is not BitmapSource source || Scroller.ViewportWidth <= 0 || Scroller.ViewportHeight <= 0) return;
        var availableW = Math.Max(100, Scroller.ViewportWidth - 56);
        var availableH = Math.Max(100, Scroller.ViewportHeight - 56);
        var zoom = Math.Min(availableW / source.PixelWidth, availableH / source.PixelHeight);
        SetZoom(Math.Clamp(zoom, MinZoom, MaxZoom), null);
        Scroller.ScrollToHorizontalOffset(0);
        Scroller.ScrollToVerticalOffset(0);
    }

    public void ZoomIn() => SetZoom(_zoom * 1.2, null);
    public void ZoomOut() => SetZoom(_zoom / 1.2, null);
    public void ResetZoom() => SetZoom(1, null);

    public void SetLocalization(IEnumerable<double[]>? sourceQuad)
    {
        if (sourceQuad is null || _sourceWidth <= 0 || _sourceHeight <= 0 || PreviewImage.Source is not BitmapSource preview)
        {
            LocalizationPolygon.Visibility = Visibility.Collapsed;
            return;
        }
        var points = sourceQuad.Where(p => p.Length >= 2).Select(p => new Point(
            p[0] / _sourceWidth * preview.PixelWidth,
            p[1] / _sourceHeight * preview.PixelHeight)).ToList();
        if (points.Count < 3) { LocalizationPolygon.Visibility = Visibility.Collapsed; return; }
        LocalizationPolygon.Points = new PointCollection(points);
        LocalizationPolygon.Visibility = Visibility.Visible;
    }

    public void SetIssues(IEnumerable<LineComparison>? issues)
    {
        IssueCanvas.Children.Clear();
        if (issues is null || PreviewImage.Source is not BitmapSource preview) return;
        foreach (var issue in issues.Where(x => !x.IsMatch && x.ActualPolygonOnSource.Count >= 3))
        {
            var polygon = new Polygon
            {
                Stroke = new SolidColorBrush(Color.FromRgb(220, 38, 38)),
                Fill = new SolidColorBrush(Color.FromArgb(35, 220, 38, 38)),
                StrokeThickness = 3,
                IsHitTestVisible = false,
                Points = new PointCollection(issue.ActualPolygonOnSource.Select(p => new Point(
                    p.X * preview.PixelWidth,
                    p.Y * preview.PixelHeight)))
            };
            IssueCanvas.Children.Add(polygon);
        }
    }

    public void ClearOverlays()
    {
        LocalizationPolygon.Points = new PointCollection();
        LocalizationPolygon.Visibility = Visibility.Collapsed;
        IssueCanvas.Children.Clear();
    }

    private void Scroller_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (PreviewImage.Source is null) return;
        SetZoom(_zoom * (e.Delta > 0 ? 1.12 : 1 / 1.12), e.GetPosition(Scroller));
        e.Handled = true;
    }

    private void SetZoom(double value, Point? anchor)
    {
        value = Math.Clamp(value, MinZoom, MaxZoom);
        if (Math.Abs(value - _zoom) < 0.0001) return;
        var old = _zoom;
        var oldH = Scroller.HorizontalOffset;
        var oldV = Scroller.VerticalOffset;
        var a = anchor ?? new Point(Scroller.ViewportWidth / 2, Scroller.ViewportHeight / 2);
        _zoom = value;
        ZoomTransform.ScaleX = ZoomTransform.ScaleY = value;
        ZoomChanged?.Invoke(value);
        var factor = value / old;
        Dispatcher.BeginInvoke(() =>
        {
            Scroller.ScrollToHorizontalOffset((oldH + a.X) * factor - a.X);
            Scroller.ScrollToVerticalOffset((oldV + a.Y) * factor - a.Y);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void ImageHost_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var pan = e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space));
        if (!pan || PreviewImage.Source is null) return;
        _panning = true;
        _panStart = e.GetPosition(Scroller);
        _panH = Scroller.HorizontalOffset;
        _panV = Scroller.VerticalOffset;
        ImageHost.CaptureMouse();
        Cursor = Cursors.Hand;
        e.Handled = true;
    }

    private void ImageHost_OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;
        var current = e.GetPosition(Scroller);
        Scroller.ScrollToHorizontalOffset(_panH - (current.X - _panStart.X));
        Scroller.ScrollToVerticalOffset(_panV - (current.Y - _panStart.Y));
    }

    private void ImageHost_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_panning) return;
        _panning = false;
        ImageHost.ReleaseMouseCapture();
        Cursor = Cursors.Arrow;
        e.Handled = true;
    }

    private void ImageHost_OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        _panning = false;
        Cursor = Cursors.Arrow;
    }
}
