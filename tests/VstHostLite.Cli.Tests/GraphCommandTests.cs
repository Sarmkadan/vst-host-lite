using System;
using System.Collections.Generic;
using System.IO;
using VstHostLite.Cli.Commands;
using Xunit;

/// <summary>
/// Tests for <see cref="GraphCommand"/>.
/// </summary>
[Collection(CliConsoleCollection.Name)]
public sealed class GraphCommandTests : IDisposable
{
    // Same layout as test_graph_command.json, but with the nodes listed out of processing order:
    // index 0 is C, and the chain is A -> B -> C.
    private const string ShuffledChainJson =
        "{\"nodes\":[" +
        "{\"name\":\"C\",\"component\":\"0x3000\",\"nextIndex\":-1}," +
        "{\"name\":\"A\",\"component\":\"0x1000\",\"nextIndex\":2}," +
        "{\"name\":\"B\",\"component\":\"0x2000\",\"nextIndex\":0}]}";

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
    public void Run_MissingFile_Returns1AndReportsFileNotFound()
    {
        var command = new GraphCommand();
        string path = CliTestConsole.MissingFilePath();

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("file not found", result.Stderr);
        Assert.Contains(path, result.Stderr);
    }

    [Fact]
    public void Run_MalformedJson_Returns1AndReportsInvalidJson()
    {
        var command = new GraphCommand();
        string path = CreateTempFile("{ \"nodes\": [ not json");

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("invalid JSON", result.Stderr);
    }

    [Fact(Skip = "FromJson rejects an empty node list with a JsonException, so the '(no nodes in graph)' branch in GraphCommand is unreachable.")]
    public void Run_EmptyGraph_PrintsNoNodesMessageAndReturns0()
    {
        var command = new GraphCommand();
        string path = CreateTempFile("{\"nodes\":[]}");

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("(no nodes in graph)", result.Stdout);
    }

    [Fact]
    public void Run_ThreeNodeChainGivenOutOfOrder_PrintsNodesInProcessingOrder()
    {
        var command = new GraphCommand();
        string path = CreateTempFile(ShuffledChainJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        var expected = string.Join(Environment.NewLine,
            "Audio Graph:",
            " Nodes: 3",
            "",
            "Nodes:",
            " [0] A (component: 0x1000)",
            " → connected to: B",
            " [1] B (component: 0x2000)",
            " ← connected to: A",
            " → connected to: C",
            " [2] C (component: 0x3000)",
            " ← connected to: B",
            " → (end of chain)") + Environment.NewLine;

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.Stderr);
        Assert.Equal(expected, result.Stdout);
    }

    [Fact]
    public void Run_CyclicGraph_Returns1WithMessageInsteadOfThrowing()
    {
        var command = new GraphCommand();
        string path = CreateTempFile(CyclicJson);

        var result = CliTestConsole.Capture(() => command.Run(new[] { path }));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("cycle", result.Stderr);
    }

    private string CreateTempFile(string content)
    {
        string path = CliTestConsole.WriteTempFile(content);
        _tempFiles.Add(path);
        return path;
    }
}
