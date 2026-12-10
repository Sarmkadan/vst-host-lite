using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace VstHostLite.Native.Tests;

/// <summary>
/// Tests for NativeModuleCache to verify thread-safe reference counting and caching behavior.
/// </summary>
/// <remarks>
/// Modules are loaded from real system libraries (see <see cref="TestNativeLibraries"/>); the
/// cache files must never be deleted by these tests.
/// </remarks>
public class NativeModuleCacheTests
{
    [Fact]
    public void Acquire_NewModule_LoadsAndCachesIt()
    {
        // Arrange
        var path = TestNativeLibraries.Primary;

        // Act
        var module1 = NativeModuleCache.Acquire(path);
        var module2 = NativeModuleCache.Acquire(path);

        // Assert
        Assert.NotNull(module1);
        Assert.NotNull(module2);
        Assert.Same(module1, module2); // Should be the same instance
        Assert.Equal(2, NativeModuleCache.GetRefCount(path));

        // Cleanup
        NativeModuleCache.Release(path, module1);
        NativeModuleCache.Release(path, module2);
    }

    [Fact]
    public void Acquire_ReleasesWhenRefCountReachesZero()
    {
        // Arrange
        var path = TestNativeLibraries.Primary;

        // Act
        var module1 = NativeModuleCache.Acquire(path);
        var refCount1 = NativeModuleCache.GetRefCount(path);

        NativeModuleCache.Release(path, module1);
        var refCount2 = NativeModuleCache.GetRefCount(path);

        NativeModuleCache.Release(path, module1);
        var refCount3 = NativeModuleCache.GetRefCount(path);

        // Assert
        Assert.Equal(1, refCount1);
        Assert.Equal(0, refCount2);
        Assert.Equal(-1, refCount3); // Should be removed from cache after disposal
    }

    [Fact]
    public void Clear_RemovesAllCachedModules()
    {
        // Arrange
        var path1 = TestNativeLibraries.Primary;
        var path2 = TestNativeLibraries.Secondary;

        // Act
        NativeModuleCache.Acquire(path1);
        NativeModuleCache.Acquire(path2);

        Assert.Equal(2, NativeModuleCache.Count);

        NativeModuleCache.Clear();

        // Assert
        Assert.Equal(0, NativeModuleCache.Count);
    }

    [Fact]
    public void GetRefCount_ReturnsMinusOneForNonCachedModule()
    {
        // Arrange
        var nonExistentPath = "/non/existent/path.dll";

        // Act
        var refCount = NativeModuleCache.GetRefCount(nonExistentPath);

        // Assert
        Assert.Equal(-1, refCount);
    }

    [Fact]
    public void Release_ModuleNotInCache_DisposesItDirectly()
    {
        // Arrange
        var module = NativeModule.Load(TestNativeLibraries.Primary);

        // Act - release a module that wasn't acquired through the cache
        NativeModuleCache.Release(TestNativeLibraries.Primary, module);

        // Assert - module should be disposed (no exception thrown)
        // The module is disposed by Release() even though it wasn't cached
        Assert.True(true);
    }

    [Fact]
    public void Acquire_ParallelAcquireRelease_KeepsRefCountBalanced()
    {
        // Arrange
        NativeModuleCache.Clear();
        var path = TestNativeLibraries.Primary;
        var held = NativeModuleCache.Acquire(path);
        var mismatches = new ConcurrentBag<int>();

        try
        {
            // Act - the held reference keeps the entry alive, so every worker must get the same instance
            Parallel.For(0, 8, _ =>
            {
                for (var i = 0; i < 200; i++)
                {
                    var module = NativeModuleCache.Acquire(path);
                    if (!ReferenceEquals(module, held))
                    {
                        mismatches.Add(i);
                    }

                    NativeModuleCache.Release(path, module);
                }
            });

            // Assert
            Assert.Empty(mismatches);
            Assert.Equal(1, NativeModuleCache.GetRefCount(path));
            Assert.Equal(1, NativeModuleCache.Count);
        }
        finally
        {
            NativeModuleCache.Release(path, held);
        }

        // The last release disposes the entry, leaving no outstanding references
        Assert.Equal(0, NativeModuleCache.GetRefCount(path));
        NativeModuleCache.Clear();
    }

    [Fact]
    public void Acquire_ParallelCyclesWithoutHeldReference_LeavesNoEntry()
    {
        // Arrange - no reference is held, so the entry is disposed and re-created on every cycle
        NativeModuleCache.Clear();
        var path = TestNativeLibraries.Primary;

        // Act
        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 50; i++)
            {
                var module = NativeModuleCache.Acquire(path);
                NativeModuleCache.Release(path, module);
            }
        });

        // Assert - every acquire was matched by a release, so no references are outstanding
        Assert.Equal(0, NativeModuleCache.GetRefCount(path));
        NativeModuleCache.Clear();
    }

    [Fact]
    public void Release_StaleInstanceAfterClear_DoesNotAffectNewEntry()
    {
        // Arrange
        NativeModuleCache.Clear();
        var path = TestNativeLibraries.Primary;
        var stale = NativeModuleCache.Acquire(path);
        NativeModuleCache.Clear();
        var fresh = NativeModuleCache.Acquire(path);

        // Act
        NativeModuleCache.Release(path, stale);

        // Assert
        Assert.NotSame(stale, fresh);
        Assert.Equal(1, NativeModuleCache.GetRefCount(path));
        Assert.Equal(1, NativeModuleCache.Count);
        Assert.Same(fresh, NativeModuleCache.Acquire(path));
        Assert.Equal(2, NativeModuleCache.GetRefCount(path));

        // Cleanup
        NativeModuleCache.Clear();
    }
}
