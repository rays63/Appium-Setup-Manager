using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Converters;

public sealed class InstallStepStateToBrushConverter : IValueConverter
{

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is InstallStepState state
            ? state switch
            {
                InstallStepState.Pending => ThemeBrushes.Muted,
                InstallStepState.Running => ThemeBrushes.Info,
                InstallStepState.Done    => ThemeBrushes.Success,
                InstallStepState.Failed  => ThemeBrushes.Danger,
                InstallStepState.Skipped => ThemeBrushes.Muted,
                _                        => Brushes.Transparent,
            }
            : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
