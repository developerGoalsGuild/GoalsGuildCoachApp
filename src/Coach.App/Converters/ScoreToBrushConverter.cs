using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Coach.App.Converters;

public sealed class ScoreToBrushConverter : IValueConverter
{
    public static readonly ScoreToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var score = value switch
        {
            double d => d,
            float f => f,
            int i => i,
            _ => 0d
        };

        var color = score switch
        {
            >= 8 => "#30D158",
            >= 6 => "#0A84FF",
            >= 4 => "#FFD60A",
            _ => "#FF453A"
        };

        return new SolidColorBrush(Color.Parse(color));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
