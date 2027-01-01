namespace AppiumSetupManager.Core.Platform;

public interface IPlatformAdapter
{
    bool IsMacOs { get; }
    bool IsWindows { get; }
    bool IsLinux { get; }

    /// <summary>Human-readable OS name for display, e.g. "macOS", "Windows", "Linux".</summary>
    string OsDisplayName { get; }

    string HomeDirectory { get; }
    string DefaultAndroidSdkPath { get; }
    string DefaultJdkSearchPath { get; }

    /// <summary>Further places a JDK may already live, searched after <see cref="DefaultJdkSearchPath"/>.</summary>
    IReadOnlyList<string> AdditionalJdkSearchPaths => [];

    string PackageManagerInstallCommand(string packageName);
    string? LocateExecutable(string name);

    /// <summary>Windows only: full path of Appium Inspector's executable, or null if it isn't installed.</summary>
    string? LocateAppiumInspector() => null;
}
