using System;
using System.Collections.Generic;
using System.IO;
using VstHostLite.Cli.Commands;
using Xunit;

/// <summary>
/// Tests for <see cref="StatsCommand"/>.
/// </summary>
[Collection(CliConsoleCollection.Name)]
public sealed class StatsCommandTests : IDisposable
{
    // A -> B -> C
    private const string ChainJson =
        "{\"nodes\":[" +
        "{\"name\":\"A\",\"component\":\"0x1000\",\"nextIndex\":1}," +
        "{\"name\":\"B\",\"component\":\"0x2000\",\"nextIndex\":2}," +
        "{\"name\":\"C\",\"component\":\"0x3000\",\"nextIndex\":-1}]}";

    // A -> B -> C -> A
    private const string CyclicJson =
        "{\"nodes\":[" +
        "{\"name\":\"A\",\"component\":\"0x1000\",\"nextIndex\":1}," +
        "{\"name\":\"B\",\"component\":\"0x2000\",\"nextIndex\":2}," +
        "{\"name\":\"C\",\"component\":\"0x3000\",\"nextIndex\":0}]}";

    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        foreach (var path in _tempFiles)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Run_ThreeNodeChain_PrintsStatisticsAndReturns0()
    {
        var command = new StatsCommand();
        string path = CreateTempFile(ChainJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        var expected = string.Join(Environment.NewLine,
            "Audio Graph Statistics:",
            " Node count: 3",
            " Edge count: 3",
            " Max depth: 2",
            " Generator count: 1",
            " Sink count: 1",
            " Detected issues: 0") + Environment.NewLine;

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Stderr);
        Assert.Equal(expected, result.Stdout);
    }

    [Fact]
    public void Run_MissingFile_Returns1AndReportsFileNotFound()
    {
        var command = new StatsCommand();
        string path = CliTestConsole.MissingFilePath();

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("file not found", result.Stderr);
        Assert.Contains(path, result.Stderr);
    }

    [Fact]
    public void Run_MalformedJson_Returns1AndReportsInvalidJson()
    {
        var command = new StatsCommand();
        string path = CreateTempFile("{ \"nodes\": [ not json");

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("invalid JSON", result.Stderr);
    }

    [Fact]
    public void Run_CyclicGraph_Returns1AndReportsCycle()
    {
        var command = new StatsCommand();
        string path = CreateTempFile(CyclicJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("contains a cycle", result.Stderr);
    }

    private string CreateTempFile(string content)
    {
        string path = CliTestConsole.WriteTempFile(content);
        _tempFiles.Add(path);
        return path;
    }
}
