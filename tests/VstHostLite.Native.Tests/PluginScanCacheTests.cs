using System.IO;
using System.Collections.Generic;
using Xunit;

namespace VstHostLite.Native.Tests;

/// <summary>
/// Contains unit tests for the <see cref="PluginScanCache"/> class.
/// </summary>
public class PluginScanCacheTests : IPluginScanCacheTests, IEquatable<PluginScanCacheTests>
{
    public bool Equals(PluginScanCacheTests? other) => other is not null;

    public override bool Equals(object? obj) => obj is PluginScanCacheTests;

    public override int GetHashCode() => HashCode.Combine(this.GetType());

    public static bool operator ==(PluginScanCacheTests? left, PluginScanCacheTests? right) => EqualityComparer<PluginScanCacheTests>.Default.Equals(left, right);

    public static bool operator !=(PluginScanCacheTests? left, PluginScanCacheTests? right) => !EqualityComparer<PluginScanCacheTests>.Default.Equals(left, right);

    /// <summary>
    /// Verifies that <see cref="PluginScanCache.TryGetFresh"/> returns false and a null result
    /// when the specified plugin path does not exist.
    /// </summary>
    [Fact]
    public void TryGetFresh_ReturnsFalse_WhenPluginDoesNotExist()
    {
        // Arrange
        var nonExistentPath = "/path/that/does/not/exist.vst3";

        // Act
        var result = PluginScanCache.TryGetFresh(nonExistentPath, out var cachedInfo);

        // Assert
        Assert.False(result);
        Assert.Null(cachedInfo);
    }

    /// <summary>
    /// Tests that saving plugin information to the cache and retrieving it using
    /// <see cref="PluginScanCache.TryGetFresh"/> preserves the data correctly.
    /// </summary>
    [Fact]
    public void SaveAndTryGetFresh_RoundtripWorks()
    {
        // Arrange
        var testPluginPath = Path.GetTempFileName() + PluginScanCacheTestsConstants.Vst3Extension;
        var cacheFilePath = testPluginPath + PluginScanCache.CacheFileExtension;

        // Save reads the plugin file's size and write time, so the file must exist.
        File.WriteAllText(testPluginPath, "dummy");

        try
        {
            var testInfos = new List<PluginClassInfo>
            {
                new PluginClassInfo("test-cid-1", "Audio Module", "Test Plugin 1"),
                new PluginClassInfo("test-cid-2", "Fx", "Test Plugin 2")
            };

            // Act - save to cache
            PluginScanCache.Save(testPluginPath, testInfos);

            // Act - retrieve from cache
            var result = PluginScanCache.TryGetFresh(testPluginPath, out var cachedInfo);

            // Assert
            Assert.True(result);
            Assert.NotNull(cachedInfo);
            Assert.Equal(2, cachedInfo?.Count);
            Assert.Equal("Test Plugin 1", cachedInfo?[0].Name);
            Assert.Equal("Test Plugin 2", cachedInfo?[1].Name);
        }
        finally
        {
            // Cleanup
            if (File.Exists(cacheFilePath))
            {
                File.Delete(cacheFilePath);
            }
            if (File.Exists(testPluginPath))
            {
                File.Delete(testPluginPath);
            }
        }
    }

    /// <summary>
    /// Ensures that <see cref="PluginScanCache.TryGetFresh"/> returns false when the cached data
    /// is older than the plugin file (stale).
    /// </summary>
    [Fact]
    public void TryGetFresh_ReturnsFalse_WhenCacheIsStale()
    {
        // Arrange
        var testPluginPath = Path.GetTempFileName() + PluginScanCacheTestsConstants.Vst3Extension;
        var cacheFilePath = testPluginPath + PluginScanCache.CacheFileExtension;

        try
        {
            // Create a test plugin file
            File.WriteAllText(testPluginPath, "dummy");

            var testInfos = new List<PluginClassInfo>
            {
                new PluginClassInfo(PluginScanCacheTestsConstants.TestCid, PluginScanCacheTestsConstants.TestCategory, PluginScanCacheTestsConstants.TestPluginName)
            };

            // Save to cache
            PluginScanCache.Save(testPluginPath, testInfos);

            // Wait a bit to ensure timestamp difference
            Thread.Sleep(PluginScanCacheTestsConstants.ShortSleepMs);

            // Modify the plugin file (making cache stale)
            File.WriteAllText(testPluginPath, "modified");

            // Act - try to get stale cache
            var result = PluginScanCache.TryGetFresh(testPluginPath, out var cachedInfo);

            // Assert - should return false because cache is stale
            Assert.False(result);
            Assert.Null(cachedInfo);
        }
        finally
        {
            // Cleanup
            if (File.Exists(cacheFilePath))
            {
                File.Delete(cacheFilePath);
            }
            if (File.Exists(testPluginPath))
            {
                File.Delete(testPluginPath);
            }
        }
    }

    /// <summary>
    /// Verifies that calling <see cref="PluginScanCache.Clear"/> for a specific plugin path
    /// deletes the associated cache file.
    /// </summary>
    [Fact]
    public void Clear_RemovesCacheFile()
    {
        // Arrange
        var testPluginPath = Path.GetTempFileName() + PluginScanCacheTestsConstants.Vst3Extension;
        var cacheFilePath = testPluginPath + PluginScanCache.CacheFileExtension;

        // Save reads the plugin file's size and write time, so the file must exist.
        File.WriteAllText(testPluginPath, "dummy");

        try
        {
            var testInfos = new List<PluginClassInfo>
            {
                new PluginClassInfo(PluginScanCacheTestsConstants.TestCid, PluginScanCacheTestsConstants.TestCategory, PluginScanCacheTestsConstants.TestPluginName)
            };

            // Save to cache
            PluginScanCache.Save(testPluginPath, testInfos);

            // Verify cache exists
            Assert.True(File.Exists(cacheFilePath));

            // Act - clear cache
            PluginScanCache.Clear(testPluginPath);

            // Assert - cache should be removed
            Assert.False(File.Exists(cacheFilePath));
        }
        finally
        {
            // Cleanup
            if (File.Exists(testPluginPath))
            {
                File.Delete(testPluginPath);
            }
        }
    }

    /// <summary>
    /// Verifies that the scan child process receives the plugin path as one unchanged argument,
    /// including quotes, spaces and a trailing backslash.
    /// </summary>
    [Theory]
    [InlineData("/plugins/Plain.vst3")]
    [InlineData("/plugins/With Space.vst3")]
    [InlineData("/plugins/Quote\"Name.vst3")]
    [InlineData("/plugins/Trailing\\")]
    public void CreateScanStartInfo_PassesPluginPathAsSingleArgument_WhenPathHasSpecialCharacters(string pluginPath)
    {
        // Act
        var startInfo = PluginScanCache.CreateScanStartInfo("vsthost", pluginPath);

        // Assert
        Assert.Equal(new[] { PluginScanCacheConstants.ScanCommandArgument, pluginPath }, startInfo.ArgumentList);
        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.RedirectStandardOutput);
        Assert.True(startInfo.RedirectStandardError);
    }

    /// <summary>
    /// Confirms that calling <see cref="PluginScanCache.ClearAll"/> removes all cache files
    /// associated with plugins in the test directory.
    /// </summary>
    [Fact]
    public void ClearAll_RemovesAllCacheFiles()
    {
        // Arrange
        var testDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(testDir);

        try
        {
            var plugin1Path = Path.Combine(testDir, "plugin1.vst3");
            var plugin2Path = Path.Combine(testDir, "plugin2.vst3");

            // Create dummy plugin files so Save can read file metadata
            File.WriteAllBytes(plugin1Path, new byte[] { 0x00 });
            File.WriteAllBytes(plugin2Path, new byte[] { 0x00 });

            var testInfos1 = new List<PluginClassInfo> { new PluginClassInfo("cid1", "Cat1", "Plugin1") };
            var testInfos2 = new List<PluginClassInfo> { new PluginClassInfo("cid2", "Cat2", "Plugin2") };

            PluginScanCache.Save(plugin1Path, testInfos1);
            PluginScanCache.Save(plugin2Path, testInfos2);

            // Verify both caches exist
            Assert.True(File.Exists(plugin1Path + PluginScanCache.CacheFileExtension));
            Assert.True(File.Exists(plugin2Path + PluginScanCache.CacheFileExtension));

            // Act - clear all caches
            PluginScanCache.ClearAll();

            // Assert - both caches should be removed
            Assert.False(File.Exists(plugin1Path + PluginScanCache.CacheFileExtension));
            Assert.False(File.Exists(plugin2Path + PluginScanCache.CacheFileExtension));
        }
        finally
        {
            // Cleanup
            if (Directory.Exists(testDir))
            {
                Directory.Delete(testDir, true);
            }
        }
    }
}
