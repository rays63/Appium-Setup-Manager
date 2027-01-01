using System.Runtime.CompilerServices;
using AppiumSetupManager.Core.Infrastructure;
using AppiumSetupManager.Core.Models;
using AppiumSetupManager.Core.Platform;

namespace AppiumSetupManager.Core.Services;

public interface IInstallerService
{
    IAsyncEnumerable<InstallStep> InstallAllAsync(CancellationToken ct = default);
    IAsyncEnumerable<InstallStep> InstallSelectedAsync(IEnumerable<string> componentNames, CancellationToken ct = default);

    /// <summary>
    /// Re-runs the install command for each named component regardless of whether DetectionService
    /// currently reports it as Found — unlike <see cref="InstallSelectedAsync"/>, which is correct to
    /// skip Found components for the Install screen's purposes. This is what lets the Updates screen
    /// actually re-run an already-installed-but-outdated-on-npm component (e.g. Appium) instead of the
    /// step silently coming back Skipped. Only NotApplicable entries are skipped here.
    /// </summary>
    IAsyncEnumerable<InstallStep> UpdateSelectedAsync(IEnumerable<string> componentNames, CancellationToken ct = default);
}

public sealed class InstallerService : IInstallerService
{
    /// <summary>Ceiling for a single install/update/repair command.</summary>
    internal static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(10);

    private readonly ICommandRunner _runner;
    private readonly IPlatformAdapter _platform;
    private readonly IEnvironmentVariableManager _envManager;
    private readonly IDetectionService _detection;
    private readonly IHistoryService _history;
    private readonly ILicensePrompt? _licensePrompt;

    // Installs started from different screens run one after the other. Side by side, a driver install
    // starts before Appium exists, or the same component is installed twice.
    private readonly SemaphoreSlim _installGate;

    public InstallerService(
        ICommandRunner runner,
        IPlatformAdapter platform,
        IEnvironmentVariableManager envManager,
        IDetectionService detection,
        IHistoryService history,
        ILicensePrompt? licensePrompt = null,
        SemaphoreSlim? installGate = null)
    {
        _installGate = installGate ?? new SemaphoreSlim(1, 1);
        _runner = runner;
        _platform = platform;
        _envManager = envManager;
        _detection = detection;
        _history = history;
        _licensePrompt = licensePrompt;
    }

    // ── Public methods ───────────────────────────────────────────────────────

    public IAsyncEnumerable<InstallStep> InstallAllAsync(CancellationToken ct = default) =>
        RunAsync(InstallCatalog.All, HistoryEntryType.Install, ct);

    public IAsyncEnumerable<InstallStep> InstallSelectedAsync(IEnumerable<string> componentNames, CancellationToken ct = default) =>
        RunAsync(Named(componentNames), HistoryEntryType.Install, ct);

    public IAsyncEnumerable<InstallStep> UpdateSelectedAsync(IEnumerable<string> componentNames, CancellationToken ct = default) =>
        RunAsync(Named(componentNames), HistoryEntryType.Update, ct);

    private static List<CatalogEntry> Named(IEnumerable<string> componentNames)
    {
        var nameSet = new HashSet<string>(componentNames, StringComparer.Ordinal);
        return InstallCatalog.All.Where(e => nameSet.Contains(e.ComponentName)).ToList();
    }

    private async IAsyncEnumerable<InstallStep> RunAsync(
        IEnumerable<CatalogEntry> entries, HistoryEntryType entryType, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await _installGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _envManager.RefreshFromSystem();

            // Scanned only once it is our turn, so what the previous run installed is skipped.
            var scan = await _detection.ScanAllAsync(ct).ConfigureAwait(false);
            var isUpdate = entryType == HistoryEntryType.Update;
            var skipSet = isUpdate ? GetUpdateSkipSet(scan) : GetSkipSet(scan);
            await foreach (var step in ExecuteStepsAsync(entries, skipSet, entryType, ct, isUpdate ? null : scan).ConfigureAwait(false))
                yield return step;
        }
        finally
        {
            _installGate.Release();
        }
    }

    // ── Private helpers ──────────────────────────────────────────────────────

    private string? ResolveCommand(CatalogEntry entry)
    {
        if (entry.MacOnly && !_platform.IsMacOs)
            return null;

        if (_platform.IsMacOs)
            return entry.MacCommand;
        if (_platform.IsWindows)
            // The path lands inside a single-quoted PowerShell string, where ' is escaped by doubling.
            return entry.WindowsCommand?.Replace(InstallCatalog.AndroidSdkPlaceholder, _platform.DefaultAndroidSdkPath.Replace("'", "''"));
        return entry.LinuxCommand;
    }

    // Some install commands do not update something that is already there.
    private static string? ToUpdateCommand(CatalogEntry entry, string? command)
    {
        const string driverInstall = "appium driver install ";

        // npm comes with Node.js, but updates on its own.
        if (command == string.Empty && entry.NpmPackageName is not null)
            return $"npm install -g {entry.NpmPackageName}@latest";
        if (command?.StartsWith(driverInstall, StringComparison.Ordinal) == true)
            return "appium driver update " + command[driverInstall.Length..];
        return command;
    }

    // Skip set for InstallSelectedAsync/InstallAllAsync: a component already Found (or simply
    // NotApplicable on this platform) needs no install step.
    private static HashSet<string> GetSkipSet(IReadOnlyList<ComponentStatus> scan) =>
        BuildSkipSet(scan, skipFound: true);

    // Skip set for UpdateSelectedAsync: NEVER skip a Found component here — a Found component may
    // still be outdated per a live npm registry check the Updates screen already performed, and the
    // whole point of "Update" is to re-run the install command in that case. Only genuinely
    // NotApplicable entries (e.g. iOS-only components on Windows/Linux) are skipped.
    private static HashSet<string> GetUpdateSkipSet(IReadOnlyList<ComponentStatus> scan) =>
        BuildSkipSet(scan, skipFound: false);

    // Some catalog entries use a user-facing name that differs from the DetectionService probe
    // that actually verifies they're present — "JDK 21" is satisfied once the "JDK" probe reports
    // Found; "Android SDK" is satisfied once "ADB" does. Without this alias, a skip set can never
    // match these two entries against a scan, so they'd be re-installed on every run even when
    // already present (e.g. "Update" on an already-current ADB re-running the whole SDK cask install
    // for no reason every single time). The alias itself now lives on InstallCatalog so the Updates
    // screen's own catalog-name↔detection-name resolution shares the exact same source of truth.
    private static HashSet<string> BuildSkipSet(IReadOnlyList<ComponentStatus> scan, bool skipFound)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var status in scan)
        {
            if (status.State == DetectionState.NotApplicable || (skipFound && status.State == DetectionState.Found))
                set.Add(status.Name);
        }

        foreach (var (catalogName, detectionName) in InstallCatalog.DetectionNameAlias)
        {
            if (set.Contains(detectionName))
                set.Add(catalogName);
        }

        return set;
    }

    /// <summary>
    /// Windows: when JAVA_HOME/ANDROID_HOME is the missing part, first try to point it at an
    /// installation that is already on disk instead of downloading another one. Returns true when that
    /// worked. Otherwise the entry leaves the skip set, so the install really runs: "java" being on PATH
    /// must not make an unset JAVA_HOME unfixable.
    /// </summary>
    private async Task<bool> TryUseExistingInstallAsync(
        CatalogEntry entry, IReadOnlyList<ComponentStatus>? scan, HashSet<string> skipSet, CancellationToken ct)
    {
        if (!_platform.IsWindows || entry.PostInstallEnvVar is null ||
            scan?.Any(s => s.Name == entry.PostInstallEnvVar && s.State == DetectionState.NotFound) != true)
            return false;

        string? home = null;
        try { home = await ConfigureHomeAsync(entry, ct).ConfigureAwait(false); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* fall through to a real install */ }

        if (string.IsNullOrEmpty(home))
        {
            skipSet.Remove(entry.ComponentName);
            return false;
        }

        try { await _history.RecordAsync(HistoryEntryType.Setup, $"Set {entry.PostInstallEnvVar}", home, null, ct).ConfigureAwait(false); }
        catch { /* swallow — non-fatal history-write failure */ }
        return true;
    }

    private Task<string?> ConfigureHomeAsync(CatalogEntry entry, CancellationToken ct) =>
        entry.PostInstallEnvVar == "ANDROID_HOME"
            ? _envManager.TryConfigureAndroidHomeAsync(ct)
            : _envManager.TryConfigureJavaHomeAsync(ct);

    private async IAsyncEnumerable<InstallStep> ExecuteStepsAsync(
        IEnumerable<CatalogEntry> entries,
        HashSet<string> skipSet,
        HistoryEntryType entryType,
        [EnumeratorCancellation] CancellationToken ct,
        IReadOnlyList<ComponentStatus>? scan = null)
    {
        // "Installed Appium" / "Updated Appium" / "Failed to install Appium" / "Failed to update Appium".
        var verb = entryType == HistoryEntryType.Update ? "update" : "install";
        var verbPast = entryType == HistoryEntryType.Update ? "Updated" : "Installed";

        foreach (var entry in entries)
        {
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);

            var command = ResolveCommand(entry);
            if (entryType == HistoryEntryType.Update)
                command = ToUpdateCommand(entry, command);

            // Null command = platform mismatch (MacOnly on non-Mac, or no command defined for platform).
            // Emit nothing — entry is silently omitted.
            if (command is null)
                continue;

            // Empty string sentinel = bundled component (e.g. npm bundled with Node.js).
            if (command == string.Empty)
            {
                yield return new InstallStep(entry.ComponentName, string.Empty, InstallStepState.Skipped, null, entry.SuggestedFix);
                continue;
            }

            if (await TryUseExistingInstallAsync(entry, scan, skipSet, ct).ConfigureAwait(false))
            {
                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Done, null, null);
                continue;
            }

            // Component already installed or not applicable — skip.
            if (skipSet.Contains(entry.ComponentName))
            {
                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Skipped, null, null);
                continue;
            }

            // The Windows command accepts Google's licence on the user's behalf, so they must agree
            // first. Without anyone to ask, the answer is no.
            if (_platform.IsWindows && entry.ComponentName == InstallCatalog.AndroidSdk &&
                (_licensePrompt is null || !await _licensePrompt.ConfirmAndroidSdkLicenseAsync(ct).ConfigureAwait(false)))
            {
                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Failed,
                    "The Android SDK licence was not accepted, so nothing was installed", "Retry and accept the licence to install the Android SDK");
                continue;
            }

            // Emit Pending before starting.
            yield return new InstallStep(entry.ComponentName, command, InstallStepState.Pending, null, null);

            yield return new InstallStep(entry.ComponentName, command, InstallStepState.Running, null, null);

            // Split command into executable + arguments on the first space.
            var spaceIdx = command.IndexOf(' ');
            var exe = spaceIdx < 0 ? command : command[..spaceIdx];
            var args = spaceIdx < 0 ? string.Empty : command[(spaceIdx + 1)..];

            var result = await _runner.RunAsync(exe, args, InstallTimeout, ct).ConfigureAwait(false);

            if (result.TimedOut)
            {
                try { await _history.RecordAsync(entryType, $"Failed to {verb} {entry.ComponentName}", "Installation timed out after 10 minutes", null, ct).ConfigureAwait(false); }
                catch { /* swallow — non-fatal history-write failure */ }

                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Failed,
                    "Installation timed out after 10 minutes", entry.SuggestedFix);
                continue;
            }

            if (!result.Success && !CommandFailure.IsAlreadyInstalled(exe, result))
            {
                var reason = CommandFailure.Describe(result);
                try { await _history.RecordAsync(entryType, $"Failed to {verb} {entry.ComponentName}", reason, null, ct).ConfigureAwait(false); }
                catch { /* swallow — non-fatal history-write failure */ }

                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Failed,
                    reason, entry.SuggestedFix);
                continue;
            }

            // Later steps may need what this one has just put on PATH.
            _envManager.RefreshFromSystem();

            // A setup program exiting 0 is not proof that the app is there.
            if (_platform.IsWindows && entry.ComponentName == InstallCatalog.AppiumInspector && AppiumInspectorLocator.Find(_platform) is null)
            {
                const string message = "The setup finished, but Appium Inspector was not found afterwards";
                try { await _history.RecordAsync(entryType, $"Failed to {verb} {entry.ComponentName}", message, null, ct).ConfigureAwait(false); }
                catch { /* swallow — non-fatal history-write failure */ }

                yield return new InstallStep(entry.ComponentName, command, InstallStepState.Failed, message, entry.SuggestedFix);
                continue;
            }

            // Post-install env var / PATH setup.
            if (_platform.IsWindows && entry.PostInstallEnvVar == "ANDROID_HOME")
            {
                // Sets ANDROID_HOME and PATH only if platform-tools is really on disk — an installer
                // exiting 0 is not proof that there is an SDK.
                string? sdk = null;
                try { sdk = await ConfigureHomeAsync(entry, ct).ConfigureAwait(false); }
                catch (Exception ex) when (ex is not OperationCanceledException) { /* reported as Failed below */ }

                if (string.IsNullOrEmpty(sdk))
                {
                    var message = $"The installer finished, but no usable Android SDK was set up at {_platform.DefaultAndroidSdkPath}";
                    try { await _history.RecordAsync(entryType, $"Failed to {verb} {entry.ComponentName}", message, null, ct).ConfigureAwait(false); }
                    catch { /* swallow — non-fatal history-write failure */ }

                    yield return new InstallStep(entry.ComponentName, command, InstallStepState.Failed, message, entry.SuggestedFix);
                    continue;
                }
            }
            else if (entry.PostInstallEnvVar == "ANDROID_HOME")
            {
                try
                {
                    await _envManager.SetUserAsync("ANDROID_HOME", _platform.DefaultAndroidSdkPath, ct)
                        .ConfigureAwait(false);
                }
                catch { /* swallow — non-fatal env setup failure */ }
            }
            else if (entry.PostInstallEnvVar == "JAVA_HOME")
            {
                try
                {
                    // Best-effort: locate the JDK we (or the user) just installed and point JAVA_HOME at it.
                    await _envManager.TryConfigureJavaHomeAsync(ct).ConfigureAwait(false);
                }
                catch { /* swallow — non-fatal env setup failure */ }
            }

            if (!_platform.IsWindows && entry.PostInstallPathDir == "<platform-tools>")
            {
                try
                {
                    await _envManager.AppendToPathAsync(
                        Path.Combine(_platform.DefaultAndroidSdkPath, "platform-tools"), ct)
                        .ConfigureAwait(false);
                }
                catch { /* swallow — non-fatal PATH update failure */ }
            }

            try { await _history.RecordAsync(entryType, $"{verbPast} {entry.ComponentName}", null, null, ct).ConfigureAwait(false); }
            catch { /* swallow — non-fatal history-write failure */ }

            yield return new InstallStep(entry.ComponentName, command, InstallStepState.Done, null, null);
        }
    }
}
