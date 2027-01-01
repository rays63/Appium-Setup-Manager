using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using AppiumSetupManager.Core.Platform;
using Microsoft.Win32;

namespace AppiumSetupManager.Core.Infrastructure;

public interface IEnvironmentVariableManager
{
    string? Get(string name);
    Task SetUserAsync(string name, string value, CancellationToken ct = default);
    Task AppendToPathAsync(string directory, CancellationToken ct = default);

    /// <summary>
    /// Windows: picks up what was saved in Windows since the program that launched this app started —
    /// new PATH folders (e.g. npm right after Node.js was installed), JAVA_HOME and ANDROID_HOME.
    /// Does nothing elsewhere.
    /// </summary>
    void RefreshFromSystem();

    /// <summary>
    /// Looks for an already-installed JDK under the platform's default JDK search path and, if
    /// found, sets JAVA_HOME to point at it. Use this when JAVA_HOME is unset but a JDK may already
    /// be present (installed outside this app, e.g. via Android Studio or a manual download).
    /// </summary>
    /// <returns>The resolved JDK home directory, or null if none was found.</returns>
    Task<string?> TryConfigureJavaHomeAsync(CancellationToken ct = default);

    /// <summary>
    /// Sets ANDROID_HOME to the platform's default Android SDK path — and appends its
    /// platform-tools directory to PATH — if a valid SDK is already present there. Use this when
    /// ANDROID_HOME is unset but the SDK may already be installed (e.g. via Android Studio).
    /// </summary>
    /// <returns>The resolved SDK directory, or null if no valid SDK was found there.</returns>
    Task<string?> TryConfigureAndroidHomeAsync(CancellationToken ct = default);
}

public sealed class EnvironmentVariableManager : IEnvironmentVariableManager
{
    private readonly IPlatformAdapter _platform;

    public EnvironmentVariableManager(IPlatformAdapter platform)
    {
        _platform = platform;
    }

    public string? Get(string name) =>
        Environment.GetEnvironmentVariable(name);

    public async Task SetUserAsync(string name, string value, CancellationToken ct = default)
    {
        // Persisted writes below (registry / shell rc file) only take effect for *new*
        // processes/shells — this app's own already-running process needs its live environment
        // updated too, or an immediate re-scan would still read the old (missing) value and never
        // show the change that was just made.
        Environment.SetEnvironmentVariable(name, value);

        if (_platform.IsWindows)
        {
            Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
        }
        else
        {
            var rcFile = GetShellRcFile();
            var marker = $"export {name}=";

            if (!await FileContainsAsync(rcFile, marker, ct).ConfigureAwait(false))
                await File.AppendAllTextAsync(rcFile, $"\nexport {name}=\"{value}\"\n", ct).ConfigureAwait(false);
        }
    }

    public async Task AppendToPathAsync(string directory, CancellationToken ct = default)
    {
        // Same reasoning as SetUserAsync above — update this process's live PATH immediately so a
        // freshly-installed executable (e.g. adb) can be found by this same run without restarting.
        var livePath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        if (!livePath.Split(Path.PathSeparator).Contains(directory))
        {
            var updatedLivePath = string.IsNullOrEmpty(livePath) ? directory : $"{livePath}{Path.PathSeparator}{directory}";
            Environment.SetEnvironmentVariable("PATH", updatedLivePath);
        }

        if (_platform.IsWindows && OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.CreateSubKey("Environment", writable: true);
            if (AppendToRegistryPath(key, directory))
                BroadcastEnvironmentChange();
        }
        else
        {
            var rcFile = GetShellRcFile();

            if (!await FileContainsAsync(rcFile, directory, ct).ConfigureAwait(false))
                await File.AppendAllTextAsync(rcFile, $"\nexport PATH=\"$PATH:{directory}\"\n", ct).ConfigureAwait(false);
        }
    }

    public void RefreshFromSystem()
    {
        if (!_platform.IsWindows || !OperatingSystem.IsWindows())
            return;

        var merged = MergePath(
            Environment.GetEnvironmentVariable("PATH"),
            Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine),
            Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User));
        Environment.SetEnvironmentVariable("PATH", merged);

        foreach (var name in new[] { "JAVA_HOME", "ANDROID_HOME" })
        {
            var live = Environment.GetEnvironmentVariable(name);
            var best = PickDirectory(
                live,
                Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User),
                Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine));
            if (best != live)
                Environment.SetEnvironmentVariable(name, best);
        }
    }

    /// <summary>
    /// The inherited value while it points to a real folder, otherwise the first saved value that does.
    /// Falls back to the inherited value.
    /// </summary>
    internal static string? PickDirectory(string? live, params string?[] saved) =>
        saved.Prepend(live).FirstOrDefault(Directory.Exists) ?? live;

    /// <summary>Appends the entries of the other lists that <paramref name="live"/> lacks, keeping its order.</summary>
    internal static string MergePath(string? live, params string?[] others)
    {
        static IEnumerable<string> Split(string? path) =>
            (path ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var seen = new HashSet<string>(Split(live).Select(e => e.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);
        var added = others.SelectMany(Split).Where(e => seen.Add(e.TrimEnd('\\')));
        return string.Join(';', new[] { (live ?? string.Empty).TrimEnd(';') }.Concat(added).Where(e => e.Length > 0));
    }

    /// <summary>
    /// Appends a directory to the "Path" value of <paramref name="environmentKey"/>, leaving existing
    /// entries byte-for-byte intact. Deliberately not Environment.Get/SetEnvironmentVariable: that pair
    /// reads the EXPANDED value and writes it back as REG_SZ, permanently destroying entries such as
    /// %USERPROFILE%\bin. Returns false when the directory was already present.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static bool AppendToRegistryPath(RegistryKey environmentKey, string directory)
    {
        var raw = environmentKey.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? string.Empty;

        static string Normalise(string entry) => Environment.ExpandEnvironmentVariables(entry.Trim()).TrimEnd('\\');
        if (raw.Split(';').Any(e => Normalise(e).Equals(Normalise(directory), StringComparison.OrdinalIgnoreCase)))
            return false;

        var kind = raw.Length == 0 ? RegistryValueKind.ExpandString : environmentKey.GetValueKind("Path");
        var separator = raw.Length == 0 || raw.EndsWith(';') ? string.Empty : ";";
        environmentKey.SetValue("Path", raw + separator + directory, kind);
        return true;
    }

    // Writing the registry directly does not notify anyone; without this, Explorer (and every terminal
    // started from it) keeps the old PATH until the next sign-in.
    [SupportedOSPlatform("windows")]
    private static void BroadcastEnvironmentChange()
    {
        const uint WM_SETTINGCHANGE = 0x001A, SMTO_ABORTIFHUNG = 0x0002;
        _ = SendMessageTimeout(new IntPtr(0xFFFF), WM_SETTINGCHANGE, IntPtr.Zero, "Environment", SMTO_ABORTIFHUNG, 1000, out _);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    public async Task<string?> TryConfigureJavaHomeAsync(CancellationToken ct = default)
    {
        var jdkHome = FindInstalledJdkHome();
        if (jdkHome is null)
            return null;

        await SetUserAsync("JAVA_HOME", jdkHome, ct).ConfigureAwait(false);
        return jdkHome;
    }

    public async Task<string?> TryConfigureAndroidHomeAsync(CancellationToken ct = default)
    {
        var sdkHome = _platform.DefaultAndroidSdkPath;
        var platformTools = Path.Combine(sdkHome, "platform-tools");
        if (!Directory.Exists(platformTools))
            return null;

        await SetUserAsync("ANDROID_HOME", sdkHome, ct).ConfigureAwait(false);
        await AppendToPathAsync(platformTools, ct).ConfigureAwait(false);
        return sdkHome;
    }

    // Searches the platform's JDK locations for a `bin/java(.exe)` executable and returns its
    // containing directory (the true JAVA_HOME) — this works across JDK vendors (Temurin, Oracle,
    // Zulu, ...) without hardcoding any vendor-specific folder naming. A full JDK (has javac) beats a
    // bare JRE, and anything known to be older than Java 11 — Appium's minimum — is ignored.
    private string? FindInstalledJdkHome()
    {
        var suffix = _platform.IsWindows ? ".exe" : string.Empty;
        // Deep enough for macOS's <root>/x.jdk/Contents/Home without walking entire JDK trees.
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true };

        return new[] { _platform.DefaultJdkSearchPath }
            .Concat(_platform.AdditionalJdkSearchPaths)
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateDirectories(root, "*", options).Order(StringComparer.OrdinalIgnoreCase))
            .Where(dir => File.Exists(Path.Combine(dir, "bin", "java" + suffix)))
            .Where(dir => ReadJavaMajorVersion(dir) is null or >= 11)
            .OrderByDescending(dir => File.Exists(Path.Combine(dir, "bin", "javac" + suffix)))
            .FirstOrDefault();
    }

    /// <summary>Major version from the JDK's own `release` file, or null when it is absent or unreadable.</summary>
    private static int? ReadJavaMajorVersion(string javaHome)
    {
        try
        {
            var line = File.ReadLines(Path.Combine(javaHome, "release"))
                .FirstOrDefault(l => l.StartsWith("JAVA_VERSION=", StringComparison.Ordinal));
            var parts = line?["JAVA_VERSION=".Length..].Trim('"').Split('.', '_', '-', '+');
            // Java 8 and older report themselves as "1.8.0_401".
            var major = parts is ["1", var legacy, ..] ? legacy : parts?[0];
            return int.TryParse(major, out var value) ? value : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private string GetShellRcFile()
    {
        var shell = Environment.GetEnvironmentVariable("SHELL") ?? string.Empty;
        return shell.Contains("zsh", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(_platform.HomeDirectory, ".zshrc")
            : Path.Combine(_platform.HomeDirectory, ".bashrc");
    }

    private static async Task<bool> FileContainsAsync(string filePath, string text, CancellationToken ct)
    {
        if (!File.Exists(filePath))
            return false;

        var content = await File.ReadAllTextAsync(filePath, ct).ConfigureAwait(false);
        return content.Contains(text, StringComparison.Ordinal);
    }
}
