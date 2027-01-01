using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AppiumSetupManager.Controls;

namespace AppiumSetupManager.Converters;

/// <summary>
/// Converts a sequence of 0..1 fractions (StorageViewModel.CategoryFractions — one per storage
/// category, each category's share of total reclaimable bytes) into a multi-segment
/// RingChart.Segments list, cycling through distinguishable greys.
/// </summary>
public sealed class FractionsToRingSegmentsConverter : IValueConverter
{
    public static readonly FractionsToRingSegmentsConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not IEnumerable enumerable)
            return null;

        var fractions = enumerable.Cast<object>().Select(o => System.Convert.ToDouble(o, culture)).ToList();
        var segments = new List<RingSegment>(fractions.Count);
        for (var i = 0; i < fractions.Count; i++)
            segments.Add(new RingSegment(fractions[i], ThemeBrushes.Chart[i % ThemeBrushes.Chart.Count]));

        return segments;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
