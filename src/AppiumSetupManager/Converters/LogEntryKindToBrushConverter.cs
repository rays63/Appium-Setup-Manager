using System.Globalization;
using Avalonia.Data.Converters;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

public sealed class LogEntryKindToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            LogEntryKind.Command => ThemeBrushes.Info,
            LogEntryKind.StdErr  => ThemeBrushes.Warning,
            LogEntryKind.Error   => ThemeBrushes.Danger,
            LogEntryKind.Info    => ThemeBrushes.Success,
            _                    => ThemeBrushes.Strong,
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
