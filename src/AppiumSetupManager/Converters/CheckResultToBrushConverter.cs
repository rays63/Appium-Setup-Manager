using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

public sealed class CheckResultToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is CheckResult r
            ? r switch
            {
                CheckResult.Pass => ThemeBrushes.Success,
                CheckResult.Warn => ThemeBrushes.Warning,
                CheckResult.Fail => ThemeBrushes.Danger,
                _                => Brushes.Transparent,
            }
            : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
