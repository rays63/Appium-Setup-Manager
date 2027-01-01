using AppiumSetupManager.Core.Models;

namespace AppiumSetupManager.Core.Services;

internal static class CommandFailure
{
    // winget's own exit codes for "nothing to do".
    private const int WingetNoApplicableUpgrade = unchecked((int)0x8A15002B);
    private const int WingetAlreadyInstalled    = unchecked((int)0x8A150061);

    /// <summary>winget reports a package that is already there, at its newest version, as an error.</summary>
    public static bool IsAlreadyInstalled(string executable, CommandResult result) =>
        executable == "winget" && result.ExitCode is WingetNoApplicableUpgrade or WingetAlreadyInstalled;

    /// <summary>
    /// The reason a command failed. Not every tool uses standard error: winget explains itself on
    /// standard output, between progress bars.
    /// </summary>
    public static string Describe(CommandResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.StdErr))
            return result.StdErr;

        var lines = result.StdOut
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.Any(char.IsLetter) && !l.Contains('█') && !l.Contains('▒'))
            .TakeLast(5)
            .ToList();

        return lines.Count > 0
            ? string.Join(Environment.NewLine, lines)
            : $"The command failed with exit code {result.ExitCode} (0x{result.ExitCode:X8}) and gave no reason";
    }
}
