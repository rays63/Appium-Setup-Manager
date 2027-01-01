using System.Runtime.Versioning;
using Microsoft.Win32;

namespace AppiumSetupManager.Core.Platform;

public sealed class WindowsAdapter : IPlatformAdapter
{
    public bool IsMacOs => false;
    public bool IsWindows => true;
    public bool IsLinux => false;
    public string OsDisplayName => "Windows";

    public string HomeDirectory => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public string DefaultAndroidSdkPath => Path.Combine(HomeDirectory, "AppData", "Local", "Android", "Sdk");
    public string DefaultJdkSearchPath => @"C:\Program Files\Eclipse Adoptium";

    // Install roots of the other common JDK vendors, plus the runtime bundled with Android Studio.
    public IReadOnlyList<string> AdditionalJdkSearchPaths =>
    [
        @"C:\Program Files\Java",
        @"C:\Program Files\Microsoft",
        @"C:\Program Files\Zulu",
        @"C:\Program Files\Amazon Corretto",
        @"C:\Program Files\BellSoft",
        Path.Combine(HomeDirectory, "AppData", "Local", "Programs", "Eclipse Adoptium"),
        @"C:\Program Files\Android\Android Studio",
    ];

    public string PackageManagerInstallCommand(string packageName) => $"winget install {packageName}";

    public string? LocateExecutable(string name)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(';');
        var exts = new[] { ".exe", ".cmd", ".bat" };
        return paths
            .SelectMany(p => exts.Select(e => Path.Combine(p, name + e)))
            .FirstOrDefault(File.Exists);
    }

    public string? LocateAppiumInspector()
    {
        const string exe = "Appium Inspector.exe";
        var folders = new List<string>
        {
            Path.Combine(HomeDirectory, "AppData", "Local", "Programs", "Appium Inspector"),
            @"C:\Program Files\Appium Inspector",
        };

        // The setup wizard lets people pick another folder; the uninstall entry records which one.
        if (OperatingSystem.IsWindows())
            folders.AddRange(InspectorUninstallFolders());

        return folders.Select(f => Path.Combine(f, exe)).FirstOrDefault(File.Exists);
    }

    [SupportedOSPlatform("windows")]
    private static List<string> InspectorUninstallFolders()
    {
        var folders = new List<string>();
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var uninstall = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
                foreach (var name in uninstall?.GetSubKeyNames() ?? [])
                {
                    using var app = uninstall!.OpenSubKey(name);
                    if (app?.GetValue("DisplayName") is string display && display.StartsWith("Appium Inspector", StringComparison.OrdinalIgnoreCase) &&
                        app.GetValue("DisplayIcon") is string icon &&
                        Path.GetDirectoryName(icon.Split(',')[0].Trim('"')) is { Length: > 0 } folder)
                        folders.Add(folder);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Unreadable registry: fall back to the usual folders.
            }
        }

        return folders;
    }
}
