namespace AppiumSetupManager.Core.Services;

/// <summary>Asks the user to accept a third-party licence before something is installed.</summary>
public interface ILicensePrompt
{
    /// <summary>True only if the user accepts the Android SDK licence, now or on an earlier install.</summary>
    Task<bool> ConfirmAndroidSdkLicenseAsync(CancellationToken ct = default);
}
