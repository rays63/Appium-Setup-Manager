using Avalonia.Controls;

namespace AppiumSetupManager.Views;

public partial class LogsView : UserControl
{
    public LogsView()
    {
        InitializeComponent();
        LogScroll.FollowEnd(LogScrollViewer);
    }
}
