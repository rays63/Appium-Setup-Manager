using Avalonia.Controls;
using Avalonia.Interactivity;
using AppiumSetupManager.Localization;

namespace AppiumSetupManager.Views;

/// <summary>Android SDK licence question. The result is true only for Accept; closing it means no.</summary>
public partial class LicenseDialog : Window
{
    public LicenseDialog() => InitializeComponent();

    private async void OnReadClick(object? sender, RoutedEventArgs e)
    {
        // The address is also shown as text, for a machine with no default browser.
        try { await Launcher.LaunchUriAsync(new Uri(Strings.LicenseDialogUrl)); }
        catch (Exception) { }
    }

    private void OnDeclineClick(object? sender, RoutedEventArgs e) => Close(false);

    private void OnAcceptClick(object? sender, RoutedEventArgs e) => Close(true);
}
