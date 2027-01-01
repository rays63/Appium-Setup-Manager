using AppiumSetupManager.Core.Platform;

namespace AppiumSetupManager.Core.Services;

/// <summary>Finds an installed Appium Inspector. Shared by the dashboard scan, Doctor and the installer.</summary>
internal static class AppiumInspectorLocator
{
    public static string? Find(IPlatformAdapter platform)
    {
        if (platform.IsWindows)
            return platform.LocateAppiumInspector() is { Length: > 0 } exe ? exe : null;

        string[] candidates =
        [
            "/Applications/Appium Inspector.app",
            Path.Combine(platform.HomeDirectory, "Applications", "Appium Inspector.app"),
        ];
        return candidates.FirstOrDefault(Directory.Exists);
    }
}
