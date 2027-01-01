using Avalonia.Controls;
using Avalonia.Threading;
using AppiumSetupManager.Core.Infrastructure;
using AppiumSetupManager.Core.Services;
using AppiumSetupManager.Views;

namespace AppiumSetupManager.Services;

/// <summary>Shows the Android SDK licence dialog once, and remembers acceptance in the settings file.</summary>
public sealed class LicensePrompt(ISettingsStore settings, Func<Window?> owner) : ILicensePrompt
{
    // Two installs started together must not open two dialogs.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<bool> ConfirmAndroidSdkLicenseAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (settings.Current.AndroidSdkLicenseAccepted)
                return true;

            var accepted = await Dispatcher.UIThread.InvokeAsync(() => ShowAsync(ct)).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            if (accepted)
                settings.Update(s => s with { AndroidSdkLicenseAccepted = true });
            return accepted;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> ShowAsync(CancellationToken ct)
    {
        if (owner() is not { } window)
            return false;

        var dialog = new LicenseDialog();
        // Cancelling the install closes the question too.
        using var registration = ct.Register(() => Dispatcher.UIThread.Post(() => dialog.Close(false)));
        return await dialog.ShowDialog<bool>(window);
    }
}
