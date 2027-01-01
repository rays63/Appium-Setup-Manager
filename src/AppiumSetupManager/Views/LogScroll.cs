using Avalonia.Controls;

namespace AppiumSetupManager.Views;

internal static class LogScroll
{
    /// <summary>Keeps a log at its newest line, until the user scrolls up to read something.</summary>
    public static void FollowEnd(ScrollViewer viewer)
    {
        var following = true;
        viewer.ScrollChanged += (_, e) =>
        {
            if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0)
            {
                if (following)
                    viewer.ScrollToEnd();
            }
            else if (e.OffsetDelta.Y != 0)
            {
                following = viewer.Offset.Y >= viewer.Extent.Height - viewer.Viewport.Height - 4;
            }
        };
    }
}
