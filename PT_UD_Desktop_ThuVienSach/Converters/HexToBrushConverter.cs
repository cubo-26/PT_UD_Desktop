using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace PT_UD_Desktop_ThuVienSach.Converters;

public sealed class HexToBrushConverter : IValueConverter
{
    public static readonly HexToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out Color color))
        {
            return new SolidColorBrush(color);
        }

        return new SolidColorBrush(Color.Parse("#2563EB"));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
