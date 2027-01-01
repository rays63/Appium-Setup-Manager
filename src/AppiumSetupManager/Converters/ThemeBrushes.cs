using Avalonia.Media;

namespace AppiumSetupManager.Converters;

/// <summary>
/// Brushes for value converters, which cannot use DynamicResource. The instances are shared and never
/// replaced: switching theme changes their colour, and everything using them repaints.
/// Colour carries meaning only; the rest of the app is black, white and grey (Themes/Colors.axaml).
/// </summary>
internal static class ThemeBrushes
{
    /// <summary>Black or white, at full contrast.</summary>
    public static readonly SolidColorBrush Strong = new();

    /// <summary>Grey, for things that sit in the background.</summary>
    public static readonly SolidColorBrush Muted = new();

    public static readonly SolidColorBrush Success = new();
    public static readonly SolidColorBrush Warning = new();
    public static readonly SolidColorBrush Danger  = new();
    public static readonly SolidColorBrush Info    = new();

    // Pale versions, for the background of a status label.
    public static readonly SolidColorBrush SuccessFill = new();
    public static readonly SolidColorBrush WarningFill = new();
    public static readonly SolidColorBrush DangerFill  = new();

    /// <summary>Distinguishable greys for multi-part charts.</summary>
    public static readonly IReadOnlyList<SolidColorBrush> Chart = [new(), new(), new(), new(), new()];

    /// <summary>A clearer yellow than Warning, for large text and rings only.</summary>
    private static readonly SolidColorBrush Partial = new();

    /// <summary>Colour for a 0-100 score: green when complete, red at zero, yellow in between.</summary>
    public static SolidColorBrush ForPercent(double percent) =>
        percent >= 100 ? Success : percent <= 0 ? Danger : Partial;

    static ThemeBrushes() => Apply(dark: true);

    public static void Apply(bool dark)
    {
        Strong.Color  = Color.Parse(dark ? "#FFFFFF" : "#000000");
        Muted.Color   = Color.Parse(dark ? "#B8B8B8" : "#555555");
        Success.Color = Color.Parse(dark ? "#4ADE80" : "#15803D");
        Warning.Color = Color.Parse(dark ? "#FBBF24" : "#B45309");
        Partial.Color = Color.Parse(dark ? "#FACC15" : "#BF8700");
        Danger.Color  = Color.Parse(dark ? "#F87171" : "#C81E1E");
        Info.Color    = Color.Parse(dark ? "#60A5FA" : "#1D4ED8");

        SuccessFill.Color = Color.Parse(dark ? "#12331F" : "#E3F5E9");
        WarningFill.Color = Color.Parse(dark ? "#3A2A06" : "#FDF0D5");
        DangerFill.Color  = Color.Parse(dark ? "#3B1414" : "#FDE8E8");

        string[] chart = dark
            ? ["#FFFFFF", "#8C8C8C", "#D0D0D0", "#666666", "#B0B0B0"]
            : ["#000000", "#8C8C8C", "#404040", "#B0B0B0", "#666666"];
        for (var i = 0; i < chart.Length; i++)
            Chart[i].Color = Color.Parse(chart[i]);
    }
}
