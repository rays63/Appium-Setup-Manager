using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

public sealed class DetectionStateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DetectionState state)
            return null;

        return state switch
        {
            DetectionState.Found         => ThemeBrushes.Success,
            DetectionState.Outdated      => ThemeBrushes.Warning,
            DetectionState.NotFound      => ThemeBrushes.Danger,
            DetectionState.NotApplicable => TransparentBrush,
            _                            => null,
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
