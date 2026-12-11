using Xunit;

/// <summary>
/// xUnit collection that serializes every test class redirecting <see cref="System.Console"/>,
/// so captured output from one test cannot interleave with another.
/// </summary>
[CollectionDefinition(CliConsoleCollection.Name, DisableParallelization = true)]
public static class CliConsoleCollection
{
    /// <summary>Collection name to pass to <see cref="CollectionAttribute"/>.</summary>
    public const string Name = "CliConsole";
}
