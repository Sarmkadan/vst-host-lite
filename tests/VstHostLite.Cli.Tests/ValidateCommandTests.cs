using System;
using System.Collections.Generic;
using System.IO;
using VstHostLite.Cli.Commands;
using Xunit;

/// <summary>
/// Tests for <see cref="ValidateCommand"/>.
/// </summary>
[Collection(CliConsoleCollection.Name)]
public sealed class ValidateCommandTests : IDisposable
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
    public void Run_ValidChain_Returns0AndReportsValid()
    {
        var command = new ValidateCommand();
        string path = CreateTempFile(ChainJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Graph is valid." + Environment.NewLine, result.Stdout);
        Assert.Equal(string.Empty, result.Stderr);
    }

    [Fact]
    public void Run_MissingFile_Returns1AndReportsFileNotFound()
    {
        var command = new ValidateCommand();
        string path = CliTestConsole.MissingFilePath();

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("file not found", result.Stderr);
        Assert.Contains(path, result.Stderr);
    }

    [Fact]
    public void Run_MalformedJson_Returns1AndReportsInvalidJson()
    {
        var command = new ValidateCommand();
        string path = CreateTempFile("{ \"nodes\": [ not json");

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("invalid JSON", result.Stderr);
    }

    [Fact]
    public void Run_CyclicGraph_Returns1AndReportsCycle()
    {
        var command = new ValidateCommand();
        string path = CreateTempFile(CyclicJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Graph validation failed", result.Stderr);
        Assert.Contains("contains a cycle", result.Stderr);
    }

    private string CreateTempFile(string content)
    {
        string path = CliTestConsole.WriteTempFile(content);
        _tempFiles.Add(path);
        return path;
    }
}
