using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

/// <summary>
/// Maps a doctor CheckResult to a pill background: green, amber or red.
/// </summary>
public sealed class CheckResultToSeverityBackgroundConverter : IValueConverter
{
    public static readonly CheckResultToSeverityBackgroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            CheckResult.Fail => ThemeBrushes.DangerFill,
            CheckResult.Warn => ThemeBrushes.WarningFill,
            CheckResult.Pass => ThemeBrushes.SuccessFill,
            _                => Brushes.Transparent,
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
