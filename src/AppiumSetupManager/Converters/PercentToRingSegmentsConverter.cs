using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Controls;

namespace AppiumSetupManager.Converters;

/// <summary>
/// Converts a single 0-100 percentage (e.g. DashboardViewModel.EnvironmentHealthPercent,
/// DoctorViewModel.HealthScorePercent) into a single-element RingChart.Segments list.
/// </summary>
public sealed class PercentToRingSegmentsConverter : IValueConverter
{
    public static readonly PercentToRingSegmentsConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var percent = value switch
        {
            double d => d,
            int i => i,
            _ => 0d,
        };

        var fraction = Math.Clamp(percent / 100.0, 0, 1);
        return new List<RingSegment> { new(fraction, ThemeBrushes.ForPercent(percent)) };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
