using System;
using System.IO;
using System.Linq;

namespace VstHostLite.Native.Tests;

/// <summary>
/// Locates real, loadable native shared libraries on the current platform. Tests that need
/// <see cref="NativeModule.Load"/> to succeed must use these: an arbitrary or empty file is
/// not a loadable native module on any platform.
/// </summary>
/// <remarks>
/// Tests must only read these paths. Never delete them: they are system libraries.
/// </remarks>
internal static class TestNativeLibraries
{
    private static readonly string[] _linuxCandidates = { "libc.so.6", "libm.so.6" };
    private static readonly string[] _linuxDirectories =
    {
        "/lib/x86_64-linux-gnu", "/lib/aarch64-linux-gnu", "/usr/lib/x86_64-linux-gnu",
        "/usr/lib/aarch64-linux-gnu", "/lib64", "/usr/lib64", "/lib", "/usr/lib"
    };

    /// <summary>
    /// Gets the path to a real native library that can be loaded on the current platform.
    /// </summary>
    public static string Primary => Resolve()[0];

    /// <summary>
    /// Gets the path to a second, different real native library, for tests that need two
    /// distinct cache keys.
    /// </summary>
    public static string Secondary => Resolve()[1];

    private static string[] Resolve()
    {
        if (OperatingSystem.IsWindows())
        {
            return new[]
            {
                Path.Combine(Environment.SystemDirectory, "kernel32.dll"),
                Path.Combine(Environment.SystemDirectory, "user32.dll")
            };
        }

        if (OperatingSystem.IsMacOS())
        {
            return new[] { "/usr/lib/libSystem.B.dylib", "/usr/lib/libc++.1.dylib" };
        }

        var found = _linuxCandidates
            .Select(name => _linuxDirectories
                .Select(dir => Path.Combine(dir, name))
                .FirstOrDefault(File.Exists))
            .Where(path => path is not null)
            .Cast<string>()
            .ToArray();

        if (found.Length < 2)
        {
            throw new PlatformNotSupportedException("Could not locate two system native libraries for tests.");
        }

        return found;
    }
}
