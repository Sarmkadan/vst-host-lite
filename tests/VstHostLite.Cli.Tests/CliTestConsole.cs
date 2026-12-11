using System;
using System.IO;

/// <summary>
/// Captures <see cref="Console.Out"/> and <see cref="Console.Error"/> while running a CLI command.
/// Callers must be in the <see cref="CliConsoleCollection"/> collection.
/// </summary>
internal static class CliTestConsole
{
    /// <summary>
    /// Runs <paramref name="run"/> with the console redirected and restores the original writers afterwards.
    /// </summary>
    /// <param name="run">The command invocation to execute.</param>
    /// <returns>The exit code returned by <paramref name="run"/> and the captured stdout and stderr text.</returns>
    public static (int ExitCode, string Stdout, string Stderr) Capture(Func<int> run)
    {
        ArgumentNullException.ThrowIfNull(run);

        var originalOut = Console.Out;
        var originalError = Console.Error;
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        try
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            int exitCode = run();
            return (exitCode, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    /// Writes <paramref name="content"/> to a new uniquely named file in the system temp directory.
    /// </summary>
    /// <param name="content">The text to write.</param>
    /// <returns>The full path of the created file.</returns>
    public static string WriteTempFile(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        string path = Path.Combine(Path.GetTempPath(), $"vsthost-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>
    /// Returns a path that does not exist on disk.
    /// </summary>
    /// <returns>A unique, non-existent file path in the system temp directory.</returns>
    public static string MissingFilePath() =>
        Path.Combine(Path.GetTempPath(), $"vsthost-test-missing-{Guid.NewGuid():N}.json");
}
