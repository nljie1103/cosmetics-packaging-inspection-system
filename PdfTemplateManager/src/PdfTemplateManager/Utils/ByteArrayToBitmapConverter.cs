using System.Globalization;
using System.Windows.Data;

namespace PdfTemplateManager.Utils;

public sealed class ByteArrayToBitmapConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes || bytes.Length == 0) return null;
        try { return ImageSourceHelper.FromPngBytes(bytes); }
        catch { return null; }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
