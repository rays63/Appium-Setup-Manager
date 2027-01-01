using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using AppiumSetupManager.Core.Models;
using AppiumSetupManager.Core.Platform;
using AppiumSetupManager.Core.Services;

namespace AppiumSetupManager.Core.Infrastructure;

public interface ICommandRunner
{
    /// <summary>Runs a command with the short default timeout — meant for quick probes.</summary>
    Task<CommandResult> RunAsync(string command, string arguments, CancellationToken ct = default);

    /// <summary>Runs a command with an explicit timeout — use for installs and other long operations.</summary>
    Task<CommandResult> RunAsync(string command, string arguments, TimeSpan timeout, CancellationToken ct = default);
    IAsyncEnumerable<(string Line, LogEntryKind Kind)> StreamAsync(string command, string arguments, CancellationToken ct = default);
}

public sealed class CommandRunner : ICommandRunner
{
    private readonly ILogService _log;
    private readonly TimeSpan _timeout;

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    public CommandRunner(ILogService log) : this(log, DefaultTimeout) { }

    internal CommandRunner(ILogService log, TimeSpan timeout)
    {
        _log = log;
        _timeout = timeout;
    }

    public Task<CommandResult> RunAsync(string command, string arguments, CancellationToken ct = default) =>
        RunAsync(command, arguments, _timeout, ct);

    public async Task<CommandResult> RunAsync(string command, string arguments, TimeSpan timeout, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _log.LogCommand($"{command} {arguments}");

        if (IsAppium(command))
            AppiumLocks.RemoveAbandoned();

        using var process = CreateProcess(command, arguments);

        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            // The executable isn't installed / isn't on PATH — this is an expected outcome for a
            // setup-manager app (that's exactly what it's meant to detect), not an exceptional one.
            _log.LogOutput(ex.Message, LogEntryKind.StdErr);
            return new CommandResult($"{command} {arguments}", -1, string.Empty, ex.Message, TimedOut: false);
        }

        var stdOutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stdErrTask = process.StandardError.ReadToEndAsync(ct);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancelled by the user or timed out: either way the command must really stop.
            await KillAsync(process, command).ConfigureAwait(false);
            if (ct.IsCancellationRequested)
            {
                _log.LogOutput($"{command}: cancelled", LogEntryKind.StdErr);
                throw;
            }

            return new CommandResult($"{command} {arguments}", -1, string.Empty, "Timed out.", TimedOut: true);
        }

        var stdOut = await stdOutTask.ConfigureAwait(false);
        var stdErr = await stdErrTask.ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(stdOut))
            _log.LogOutput(stdOut.Trim(), LogEntryKind.StdOut);
        if (!string.IsNullOrWhiteSpace(stdErr))
            _log.LogOutput(stdErr.Trim(), LogEntryKind.StdErr);

        return new CommandResult($"{command} {arguments}", process.ExitCode, stdOut.Trim(), stdErr.Trim(), TimedOut: false);
    }

    public async IAsyncEnumerable<(string Line, LogEntryKind Kind)> StreamAsync(
        string command,
        string arguments,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        _log.LogCommand($"{command} {arguments}");

        if (IsAppium(command))
            AppiumLocks.RemoveAbandoned();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(_timeout);
        var linkedCt = timeoutCts.Token;

        using var process = CreateProcess(command, arguments);

        string? startFailure = null;
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            startFailure = ex.Message;
        }

        if (startFailure is not null)
        {
            _log.LogOutput(startFailure, LogEntryKind.StdErr);
            yield return (startFailure, LogEntryKind.StdErr);
            yield break;
        }

        var lineChannel = Channel.CreateUnbounded<(string Line, LogEntryKind Kind)>(new UnboundedChannelOptions
        {
            SingleWriter = false,
            SingleReader = true,
        });

        // Readers catch cancellation internally so Task.WhenAll always completes,
        // which lets the ContinueWith call lineChannel.Writer.Complete() reliably.
        var stdOutReader = Task.Run(async () =>
        {
            try
            {
                string? line;
                while ((line = await process.StandardOutput.ReadLineAsync(linkedCt).ConfigureAwait(false)) is not null)
                    lineChannel.Writer.TryWrite((line, LogEntryKind.StdOut));
            }
            catch (OperationCanceledException) { }
        }, CancellationToken.None);

        var stdErrReader = Task.Run(async () =>
        {
            try
            {
                string? line;
                while ((line = await process.StandardError.ReadLineAsync(linkedCt).ConfigureAwait(false)) is not null)
                    lineChannel.Writer.TryWrite((line, LogEntryKind.StdErr));
            }
            catch (OperationCanceledException) { }
        }, CancellationToken.None);

        _ = Task.WhenAll(stdOutReader, stdErrReader)
            .ContinueWith(_ => lineChannel.Writer.Complete(), TaskScheduler.Default);

        // C# CS1626: yield return is not allowed inside a try-catch block.
        // The channel is completed by the ContinueWith above when both readers
        // finish (including on timeout/cancellation), so ReadAllAsync terminates cleanly.
        var readToEnd = false;
        try
        {
            await foreach (var entry in lineChannel.Reader.ReadAllAsync(ct))
            {
                _log.LogOutput(entry.Line, entry.Kind);
                yield return entry;
            }

            readToEnd = !timeoutCts.IsCancellationRequested;
        }
        finally
        {
            // Timeout, cancellation, or a caller that stopped reading: the command must really stop.
            if (!readToEnd)
                await KillAsync(process, command).ConfigureAwait(false);
        }

        if (!readToEnd && !ct.IsCancellationRequested)
            _log.LogError($"{command} {arguments}: stream timed out after {_timeout.TotalSeconds}s");

        try { await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false); }
        catch (InvalidOperationException) { }
    }

    private static bool IsAppium(string command) =>
        Path.GetFileNameWithoutExtension(command).Equals("appium", StringComparison.OrdinalIgnoreCase);

    /// <summary>Kills the command with everything it started, and waits briefly for it to be gone.</summary>
    private static async Task KillAsync(Process process, string command)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException or OperationCanceledException)
        {
            // Already gone, or a child that Windows does not let us stop (e.g. an elevated installer).
        }

        if (IsAppium(command))
            AppiumLocks.RemoveAbandoned();
    }

    /// <summary>
    /// On Windows, npm/appium/avdmanager are .cmd/.bat shims, and Process.Start (UseShellExecute=false)
    /// only ever tries a bare name as .exe. Such shims must be launched by FULL path: started by bare
    /// name ("npm.cmd"), their own %~dp0 lookup resolves against the wrong directory and they fail.
    /// Everything else is passed through untouched.
    /// </summary>
    private static string ResolveFileName(string command)
    {
        if (!OperatingSystem.IsWindows() || Path.HasExtension(command) || Path.GetFileName(command) != command)
            return command;

        var located = new WindowsAdapter().LocateExecutable(command);
        var isShim = Path.GetExtension(located)?.ToLowerInvariant() is ".cmd" or ".bat";
        return isShim ? located! : command;
    }

    private static Process CreateProcess(string command, string arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ResolveFileName(command),
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // node, npm, appium and winget all write UTF-8, whatever the console code page is.
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        // Every command this app runs is meant to complete unattended — this is a setup-manager,
        // not an interactive shell. NONINTERACTIVE is Homebrew's own documented opt-out of prompts
        // (e.g. its install script); harmless for every other command, which never reads it.
        startInfo.Environment["NONINTERACTIVE"] = "1";

        // Colour codes would show up as junk characters in the log and in error messages.
        startInfo.Environment["NO_COLOR"] = "1";
        startInfo.Environment.Remove("FORCE_COLOR");

        return new Process { StartInfo = startInfo };
    }
}
