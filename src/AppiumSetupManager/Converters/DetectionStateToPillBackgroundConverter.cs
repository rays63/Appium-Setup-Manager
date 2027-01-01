using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

/// <summary>
/// Presentation-only converter mapping a DetectionState to a pill background:
/// green when installed, amber when outdated, red when missing.
/// </summary>
public sealed class DetectionStateToPillBackgroundConverter : IValueConverter
{
    public static readonly DetectionStateToPillBackgroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DetectionState state
            ? state switch
            {
                DetectionState.Found    => ThemeBrushes.SuccessFill,
                DetectionState.Outdated => ThemeBrushes.WarningFill,
                DetectionState.NotFound => ThemeBrushes.DangerFill,
                _                       => Brushes.Transparent,
            }
            : Brushes.Transparent;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
