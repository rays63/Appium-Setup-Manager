using System.Globalization;
using Avalonia.Data.Converters;

namespace AppiumSetupManager.Converters;

/// <summary>Colours a 0-100 score to match its ring (see <see cref="ThemeBrushes.ForPercent"/>).</summary>
public sealed class PercentToBrushConverter : IValueConverter
{
    public static readonly PercentToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double percent ? ThemeBrushes.ForPercent(percent) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
