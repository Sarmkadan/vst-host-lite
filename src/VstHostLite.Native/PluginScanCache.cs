using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VstHostLite.Native;

/// <summary>
/// Provides caching for VST3 plugin scanning results.
/// Caches plugin path -> (file size, last write time, list of PluginClassInfo)
/// Invalidates entries when the plugin file's modification time or size changes.
/// Supports process-isolated scanning to prevent crashes from affecting the main process.
/// </summary>
public static class PluginScanCache
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public const string CacheFileExtension = ".vst3.cache.json";
    public const int CacheSchemaVersion = 2;

    /// <summary>
    /// Gets or sets an optional callback for cache diagnostic messages.
    /// </summary>
    public static Action<string>? Log { get; set; }

    /// <summary>
    /// Tracks all cache file paths created by Save, so ClearAll can find them.
    /// </summary>
    private static readonly HashSet<string> _knownCacheFiles = new(StringComparer.Ordinal);

    private static string ToLogValue(string value)
    {
        return value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }

    private static void WriteLog(string message)
    {
        Log?.Invoke(message);
    }

    /// <summary>
    /// Cache entry structure containing metadata for validation.
    /// </summary>
    private sealed class CacheEntry
    {
        /// <summary>
        /// Schema version for cache format compatibility.
        /// </summary>
        public int SchemaVersion { get; set; } = CacheSchemaVersion;

        /// <summary>
        /// File size of the plugin at the time of caching (bytes).
        /// </summary>
        public long FileSize { get; set; }

        /// <summary>
        /// Last write time of the plugin at the time of caching (UTC).
        /// </summary>
        public DateTime LastWriteTimeUtc { get; set; }

        /// <summary>
        /// List of plugin class information.
        /// </summary>
        public List<PluginClassInfo>? PluginClasses { get; set; }
    }

    /// <summary>
    /// Gets the cache file path for a plugin.
    /// </summary>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    /// <returns>The path to the cache file.</returns>
    private static string GetCacheFilePath(string pluginPath)
    {
        return pluginPath + CacheFileExtension;
    }

    /// <summary>
    /// Attempts to get cached plugin class info for a plugin path.
    /// Returns null if cache is invalid or doesn't exist.
    /// </summary>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    /// <param name="cachedInfo">Output: cached plugin class info if valid.</param>
    /// <returns>True if valid cached data exists; false otherwise.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pluginPath"/> is <see langword="null"/></exception>
    /// <exception cref="ArgumentException"><paramref name="pluginPath"/> is empty or whitespace</exception>
    public static bool TryGetFresh(string? pluginPath, out List<PluginClassInfo>? cachedInfo)
    {
        ArgumentNullException.ThrowIfNull(pluginPath);

        if (string.IsNullOrWhiteSpace(pluginPath))
        {
            throw new ArgumentException(PluginScanCacheConstants.PluginPathEmptyOrWhitespaceErrorMessage, nameof(pluginPath));
        }

        cachedInfo = null;

        if (!File.Exists(pluginPath))
        {
            WriteLog($"event=cache_miss reason=plugin_file_missing pluginPath=\"{ToLogValue(pluginPath)}\"");
            return false;
        }

        var cacheFilePath = GetCacheFilePath(pluginPath);

        // Check if cache file exists
        if (!File.Exists(cacheFilePath))
        {
            WriteLog($"event=cache_miss reason=cache_file_missing pluginPath=\"{ToLogValue(pluginPath)}\"");
            return false;
        }

        try
        {
            var pluginFileInfo = new FileInfo(pluginPath);
            var cacheEntry = JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(cacheFilePath), _jsonOptions);

            // Validate cache entry structure
            if (cacheEntry?.PluginClasses == null || cacheEntry.SchemaVersion != CacheSchemaVersion)
            {
                // Invalid schema version or missing data, treat as stale
                WriteLog($"event=cache_miss reason=stale pluginPath=\"{ToLogValue(pluginPath)}\"");
                File.Delete(cacheFilePath);
                return false;
            }

            // Check if plugin file has changed since cache was created
            // Use both file size and last write time for more robust invalidation
            if (cacheEntry.FileSize != pluginFileInfo.Length ||
                cacheEntry.LastWriteTimeUtc != pluginFileInfo.LastWriteTimeUtc)
            {
                // Plugin file has changed, invalidate cache
                WriteLog($"event=cache_miss reason=stale pluginPath=\"{ToLogValue(pluginPath)}\"");
                File.Delete(cacheFilePath);
                return false;
            }

            cachedInfo = cacheEntry.PluginClasses;
            WriteLog($"event=cache_hit pluginPath=\"{ToLogValue(pluginPath)}\"");
            return true;
        }
        catch (Exception ex)
        {
            // If any error occurs reading/deserializing cache, treat as invalid
            WriteLog($"event=cache_error operation=read pluginPath=\"{ToLogValue(pluginPath)}\" message=\"{ToLogValue(ex.Message)}\"");
            return false;
        }
    }

    /// <summary>
    /// Scans a plugin using a child process for crash isolation.
    /// </summary>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    /// <returns>List of plugin class information, or null if scanning failed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="pluginPath"/> is <see langword="null"/></exception>
    /// <exception cref="ArgumentException"><paramref name="pluginPath"/> is empty or whitespace</exception>
    public static List<PluginClassInfo>? ScanWithIsolation(string? pluginPath)
    {
        ArgumentNullException.ThrowIfNull(pluginPath);

        if (string.IsNullOrWhiteSpace(pluginPath))
        {
            throw new ArgumentException(PluginScanCacheConstants.PluginPathEmptyOrWhitespaceErrorMessage, nameof(pluginPath));
        }

        if (!File.Exists(pluginPath))
        {
            return null;
        }

        try
        {
            // Use process isolation to scan the plugin
            // This prevents crashes in the plugin from affecting the main process
            using var process = new Process
            {
                StartInfo = CreateScanStartInfo(
                    Environment.ProcessPath ?? throw new InvalidOperationException(PluginScanCacheConstants.CouldNotDetermineProcessPathErrorMessage),
                    pluginPath)
            };

            process.Start();

            // Drain both pipes while the child runs. Reading only after WaitForExit would
            // deadlock once the child fills the pipe buffer, and the scan would time out.
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            // Wait for completion with timeout to prevent hanging
            if (!process.WaitForExit(PluginScanCacheConstants.ProcessTimeoutMilliseconds)) // 10 second timeout
            {
                // Kill the whole tree so plugin helper processes do not outlive the scan
                process.Kill(entireProcessTree: true);
                return null;
            }

            // Bound the wait in case a grandchild process keeps the pipes open after the child exits
            if (!Task.WaitAll(new Task[] { outputTask, errorTask }, PluginScanCacheConstants.ProcessTimeoutMilliseconds))
            {
                return null;
            }

            if (process.ExitCode != 0)
            {
                // Non-zero exit code indicates failure (e.g., plugin crashed during scan)
                return null;
            }

            var output = outputTask.Result;
            var error = errorTask.Result;

            if (!string.IsNullOrWhiteSpace(error))
            {
                // Log errors to stderr but continue with empty result
                Console.Error.WriteLine(error);
            }

            if (string.IsNullOrWhiteSpace(output))
            {
                return null;
            }

            // Parse JSON output from child process
            var infos = JsonSerializer.Deserialize<List<PluginClassInfo>>(output, _jsonOptions);
            return infos;
        }
        catch (Exception ex)
        {
            // If anything goes wrong with process isolation, report it and return null
            // This allows the caller to fall back to non-isolated scanning
            WriteLog($"event=scan_error pluginPath=\"{ToLogValue(pluginPath)}\" message=\"{ToLogValue(ex.Message)}\"");
            return null;
        }
    }

    /// <summary>
    /// Builds the start info for the child process that scans a single plugin.
    /// The plugin path is added as a separate argument, so quotes, spaces and trailing backslashes are passed through unchanged.
    /// </summary>
    /// <param name="executablePath">The executable to start (normally the current process path).</param>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    /// <returns>Start info with redirected stdout/stderr and no shell.</returns>
    internal static ProcessStartInfo CreateScanStartInfo(string executablePath, string pluginPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };
        startInfo.ArgumentList.Add(PluginScanCacheConstants.ScanCommandArgument);
        startInfo.ArgumentList.Add(pluginPath);
        return startInfo;
    }

    /// <summary>
    /// Stores plugin class info in the cache.
    /// </summary>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    /// <param name="pluginClassInfos">List of plugin class info to cache.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pluginPath"/> is <see langword="null"/></exception>
    /// <exception cref="ArgumentException"><paramref name="pluginPath"/> is empty or whitespace</exception>
    /// <exception cref="ArgumentNullException"><paramref name="pluginClassInfos"/> is <see langword="null"/></exception>
    public static void Save(string pluginPath, List<PluginClassInfo> pluginClassInfos)
    {
        ArgumentNullException.ThrowIfNull(pluginPath);
        ArgumentNullException.ThrowIfNull(pluginClassInfos);

        if (string.IsNullOrWhiteSpace(pluginPath))
        {
            throw new ArgumentException(PluginScanCacheConstants.PluginPathEmptyOrWhitespaceErrorMessage, nameof(pluginPath));
        }

        if (pluginClassInfos.Count == 0)
        {
            // Don't cache empty results
            return;
        }

        var cacheFilePath = GetCacheFilePath(pluginPath);
        var pluginFileInfo = new FileInfo(pluginPath);

        var entry = new CacheEntry
        {
            SchemaVersion = CacheSchemaVersion,
            FileSize = pluginFileInfo.Length,
            LastWriteTimeUtc = pluginFileInfo.LastWriteTimeUtc,
            PluginClasses = pluginClassInfos
        };

        var json = JsonSerializer.Serialize(entry, _jsonOptions);
        File.WriteAllText(cacheFilePath, json);
        lock (_knownCacheFiles)
        {
            _knownCacheFiles.Add(cacheFilePath);
        }
        WriteLog($"event=cache_save pluginPath=\"{ToLogValue(pluginPath)}\"");
    }

    /// <summary>
    /// Clears the cache for a specific plugin.
    /// </summary>
    /// <param name="pluginPath">The path to the VST3 plugin.</param>
    public static void Clear(string pluginPath)
    {
        var cacheFilePath = GetCacheFilePath(pluginPath);
        if (File.Exists(cacheFilePath))
        {
            File.Delete(cacheFilePath);
        }

        WriteLog($"event=cache_clear pluginPath=\"{ToLogValue(pluginPath)}\"");
    }

    /// <summary>
    /// Clears all plugin scan caches.
    /// </summary>
    public static void ClearAll()
    {
        // Collect all cache files: from the assembly directory and from the tracked set
        var filesToDelete = new HashSet<string>(StringComparer.Ordinal);

        var directory = Path.GetDirectoryName(typeof(PluginScanCache).Assembly.Location);
        if (directory != null)
        {
            foreach (var f in Directory.GetFiles(directory, "*" + CacheFileExtension))
            {
                filesToDelete.Add(f);
            }
        }

        lock (_knownCacheFiles)
        {
            foreach (var f in _knownCacheFiles)
            {
                filesToDelete.Add(f);
            }
            _knownCacheFiles.Clear();
        }

        foreach (var cacheFile in filesToDelete)
        {
            try
            {
                File.Delete(cacheFile);
            }
            catch
            {
                // Ignore errors during cleanup
            }
        }
    }
}
