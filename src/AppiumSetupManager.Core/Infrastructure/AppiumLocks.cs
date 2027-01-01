namespace AppiumSetupManager.Core.Infrastructure;

/// <summary>
/// Appium guards its extension manifest with lock files. An Appium process that is killed (Cancel, a
/// timeout, a crash) leaves them behind, and every later "appium driver ..." command then hangs until
/// they are deleted by hand.
/// </summary>
internal static class AppiumLocks
{
    /// <summary>Deletes the current user's Appium lock files that no running process holds.</summary>
    public static void RemoveAbandoned()
    {
        // Appium keeps a lock file open for as long as it holds the lock. Only Windows lets us see that
        // from outside; elsewhere a live lock looks the same as an abandoned one, so leave them alone.
        if (!OperatingSystem.IsWindows())
            return;

        // Same lookup as Node's os.homedir().
        var home = Environment.GetEnvironmentVariable("USERPROFILE")
                   ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appiumHome = Environment.GetEnvironmentVariable("APPIUM_HOME") is { Length: > 0 } custom
            ? custom
            : Path.Combine(home, ".appium");

        RemoveAbandoned(
            Path.Combine(home, ".cache", "appium", "locks"),
            Path.Combine(appiumHome, "node_modules", ".cache", "appium", ".install.lock"));
    }

    internal static void RemoveAbandoned(string manifestLocksDirectory, string installLock)
    {
        try
        {
            if (Directory.Exists(manifestLocksDirectory))
            {
                foreach (var file in Directory.GetFiles(manifestLocksDirectory, "*.lock"))
                    DeleteIfUnused(file);
            }

            if (File.Exists(installLock))
                DeleteIfUnused(installLock);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Best effort: the Appium command itself reports a lock it cannot get.
        }
    }

    private static void DeleteIfUnused(string file)
    {
        try
        {
            // Opening with no sharing fails while any process has the file open. Deleting through that
            // same handle leaves no gap in which another process could take the lock.
            using var _ = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // In use, or already gone.
        }
    }
}
