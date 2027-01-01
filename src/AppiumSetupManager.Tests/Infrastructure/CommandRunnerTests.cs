using System.Runtime.InteropServices;
using AppiumSetupManager.Core.Infrastructure;
using AppiumSetupManager.Core.Models;
using AppiumSetupManager.Core.Services;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AppiumSetupManager.Tests.Infrastructure;

// Shares a collection with EnvironmentVariableManagerTests: both temporarily change this process's PATH.
[Collection("ProcessPath")]
public class CommandRunnerTests
{
    private static ILogService CreateLogMock() => Substitute.For<ILogService>();

    private static (string Command, string Arguments) EchoCommand(string text) =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? ("cmd", $"/c echo {text}")
            : ("echo", text);

    private static (string Command, string Arguments) SleepCommand(int seconds) =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? ("cmd", $"/c ping -n {seconds + 1} 127.0.0.1 > nul")
            : ("sleep", $"{seconds}");

    private static (string Command, string Arguments) ExitOneCommand() =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? ("cmd", "/c exit 1")
            : ("bash", "-c \"exit 1\"");

    [Fact]
    public async Task RunAsync_SuccessfulCommand_ReturnsExitCodeZero()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);
        var (cmd, args) = EchoCommand("hello");

        var result = await sut.RunAsync(cmd, args);

        result.Success.Should().BeTrue();
        result.ExitCode.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_NonZeroExitCode_ReturnsFailure()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);
        var (cmd, args) = ExitOneCommand();

        var result = await sut.RunAsync(cmd, args);

        result.Success.Should().BeFalse();
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    public async Task RunAsync_CapturesStdOut()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);
        var (cmd, args) = EchoCommand("hello");

        var result = await sut.RunAsync(cmd, args);

        result.StdOut.Should().Contain("hello");
    }

    [Fact]
    public async Task RunAsync_TimedOut_ReturnsTimedOutResult()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log, TimeSpan.FromSeconds(1));
        var (cmd, args) = SleepCommand(5);

        var result = await sut.RunAsync(cmd, args);

        result.TimedOut.Should().BeTrue();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task StreamAsync_YieldsLines()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);

        string cmd, args;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            cmd = "cmd";
            // No space before && — cmd's echo includes everything up to the operator in its
            // output, so "echo line1 &&" would emit "line1 " with a trailing space.
            args = "/c echo line1&&echo line2&&echo line3";
        }
        else
        {
            cmd = "bash";
            args = "-c \"printf 'line1\\nline2\\nline3\\n'\"";
        }

        var results = new List<(string Line, LogEntryKind Kind)>();
        await foreach (var entry in sut.StreamAsync(cmd, args))
            results.Add(entry);

        results.Should().HaveCountGreaterOrEqualTo(3);
        results.Where(e => e.Kind == LogEntryKind.StdOut).Select(e => e.Line)
               .Should().Contain("line1").And.Contain("line2").And.Contain("line3");
    }

    [Fact]
    public async Task StreamAsync_YieldsStdErrLines()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);

        string cmd, args;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            cmd = "cmd";
            args = "/c echo errline 1>&2";
        }
        else
        {
            cmd = "bash";
            args = "-c \"echo errline >&2\"";
        }

        var results = new List<(string Line, LogEntryKind Kind)>();
        await foreach (var entry in sut.StreamAsync(cmd, args))
            results.Add(entry);

        results.Should().Contain(e => e.Kind == LogEntryKind.StdErr && e.Line.Contains("errline"));
    }

    [Fact]
    public async Task RunAsync_LogCommandCalledOnce()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);
        var (cmd, args) = EchoCommand("hello");

        await sut.RunAsync(cmd, args);

        log.Received(1).LogCommand(Arg.Any<string>());
    }

    [Fact]
    public async Task RunAsync_ExecutableNotFound_ReturnsFailureInsteadOfThrowing()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);

        // A command name that will never exist on PATH — this is the exact real-world case of a
        // dependency the app hasn't detected/installed yet (e.g. "appium" before it's installed).
        var result = await sut.RunAsync("asm-definitely-not-a-real-binary", "--version");

        result.Success.Should().BeFalse();
        result.TimedOut.Should().BeFalse();
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    public async Task StreamAsync_ExecutableNotFound_YieldsFailureInsteadOfThrowing()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);

        var results = new List<(string Line, LogEntryKind Kind)>();
        await foreach (var entry in sut.StreamAsync("asm-definitely-not-a-real-binary", "--version"))
            results.Add(entry);

        results.Should().ContainSingle(e => e.Kind == LogEntryKind.StdErr);
    }

    [Fact]
    public async Task RunAsync_CapturesStdErr()
    {
        var log = CreateLogMock();
        var sut = new CommandRunner(log);

        string cmd, args;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            cmd = "cmd";
            args = "/c echo errormsg 1>&2";
        }
        else
        {
            cmd = "bash";
            args = "-c \"echo errormsg >&2\"";
        }

        var result = await sut.RunAsync(cmd, args);

        result.StdErr.Should().Contain("errormsg");
    }

    [Fact]
    public async Task RunAsync_ExplicitTimeout_OverridesDefault()
    {
        var sut = new CommandRunner(CreateLogMock(), TimeSpan.FromSeconds(1));
        var (cmd, args) = SleepCommand(2);

        var result = await sut.RunAsync(cmd, args, TimeSpan.FromSeconds(30));

        result.TimedOut.Should().BeFalse();
        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_ReadsUtf8Output()
    {
        if (!OperatingSystem.IsWindows())
            return;

        // The bytes Appium writes for "√ done", whatever the console code page is.
        var file = Path.GetTempFileName();
        File.WriteAllBytes(file, [0xE2, 0x88, 0x9A, 0x20, 0x64, 0x6F, 0x6E, 0x65]);
        try { (await new CommandRunner(CreateLogMock()).RunAsync("cmd", $"/c type \"{file}\"")).StdOut.Should().Be("√ done"); }
        finally { File.Delete(file); }
    }

    /// <summary>Starts a command whose child process writes a file after 3 s, unless it is killed first.</summary>
    private static (string Command, string Arguments) DelayedWrite(string file) =>
        OperatingSystem.IsWindows()
            ? ("cmd", $"/c ping -n 4 127.0.0.1 > nul & echo alive> \"{file}\"")
            : ("bash", $"-c \"sleep 3; echo alive > '{file}'\"");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UserCancel_StopsTheRunningCommand(bool stream)
    {
        var file = Path.Combine(Path.GetTempPath(), $"asm-cancel-{Guid.NewGuid():N}.txt");
        var sut = new CommandRunner(CreateLogMock());
        var (cmd, args) = DelayedWrite(file);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(700));

        Func<Task> act = async () =>
        {
            if (stream)
                await foreach (var _ in sut.StreamAsync(cmd, args, cts.Token)) { }
            else
                await sut.RunAsync(cmd, args, TimeSpan.FromMinutes(1), cts.Token);
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        await Task.Delay(TimeSpan.FromSeconds(4));
        var survived = File.Exists(file);
        File.Delete(file);
        survived.Should().BeFalse("the cancelled command must not keep running");
    }

    [Fact]
    public void AppiumLocks_RemovesAbandonedLocks_ButNotOnesInUse()
    {
        if (!OperatingSystem.IsWindows())
            return; // Whether a lock is in use can only be seen on Windows.

        var dir = Directory.CreateTempSubdirectory("asm-locks-").FullName;
        try
        {
            string New(string name) { var p = Path.Combine(dir, name); File.WriteAllText(p, ""); return p; }
            var abandoned = New("a.lock");
            var held = New("b.lock");
            var other = New("notes.txt");
            var install = New(".install.lock.test");

            // Node opens its files with full sharing, so a plain delete would succeed on a live lock.
            using (new FileStream(held, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                AppiumLocks.RemoveAbandoned(dir, install);

            File.Exists(abandoned).Should().BeFalse();
            File.Exists(install).Should().BeFalse();
            File.Exists(held).Should().BeTrue();
            File.Exists(other).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_WindowsCmdShim_IsFoundOnPathByBareName()
    {
        if (!OperatingSystem.IsWindows())
            return; // .cmd shims (npm, appium) only exist on Windows.

        // The shim reads a sibling file via %~dp0, as npm.cmd does — so this also proves it was
        // launched by full path. The space in the directory name mirrors "C:\Program Files\nodejs".
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"asm shim {Guid.NewGuid():N}")).FullName;
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        try
        {
            File.WriteAllText(Path.Combine(dir, "sibling.txt"), "from-sibling");
            File.WriteAllText(Path.Combine(dir, "asm-test-shim.cmd"), "@type \"%~dp0sibling.txt\"\r\n@echo arg=%1\r\n");
            Environment.SetEnvironmentVariable("PATH", $"{originalPath};{dir}");

            var result = await new CommandRunner(CreateLogMock()).RunAsync("asm-test-shim", "--version");

            result.Success.Should().BeTrue(result.StdErr);
            result.StdOut.Should().Contain("from-sibling").And.Contain("arg=--version");
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
            Directory.Delete(dir, recursive: true);
        }
    }
}
