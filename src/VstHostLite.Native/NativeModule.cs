using System.Runtime.InteropServices;

namespace VstHostLite.Native;

/// <summary>
/// Thin wrapper around a loaded VST3 bundle. On Windows a .vst3 is really a
/// DLL; on Linux/macOS it is a bundle directory with the shared object inside.
/// We only ever got Windows-style single-file modules to load reliably.
/// </summary>
public sealed class NativeModule : IDisposable, IEquatable<NativeModule>
{
    private nint _handle;
    private bool _entered;
    private bool _disposed;
    private ExitDelegate? _exitDelegate;

    /// <summary>
    /// Gets the file system path to the loaded VST3 module.
    /// </summary>
    /// <value>The absolute or relative path to the VST3 module file.</value>
    /// <summary>
    /// Gets the file system path to the loaded VST3 module.
    /// </summary>
    /// <value>The absolute or relative path to the VST3 module file.</value>
    /// <summary>
    /// Gets the file system path to the loaded VST3 module.
    /// </summary>
    /// <value>The absolute or relative path to the VST3 module file.</value>
    public string Path { get; }

    private NativeModule(string path, nint handle, ExitDelegate? exitDelegate)
    {
        Path = path;
        _handle = handle;
        _exitDelegate = exitDelegate;
    }

    public static NativeModule Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!File.Exists(path))
            throw new FileNotFoundException("VST3 module not found", path);

        if (!NativeLibrary.TryLoad(path, out var handle))
            throw new DllNotFoundException($"could not load native module: {path}");

        var module = new NativeModule(path, handle, null);
        try
        {
            module.Enter();
        }
        catch
        {
            // Entry failed or threw: release the handle now rather than waiting for the finalizer.
            module.Dispose();
            throw;
        }

        return module;
    }

    public static ModuleLoadResult TryLoad(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        try
        {
            var module = Load(path);
            return new ModuleLoadResult(true, module, null);
        }
        catch (Exception ex)
        {
            return new ModuleLoadResult(false, null, ex.Message);
        }
    }

    // VST3 requires the module entry point to be called once before any
    // factory calls, and the exit point on unload. Names differ per platform.
    private void Enter()
    {
        var entry = OperatingSystem.IsWindows() ? "InitDll"
            : OperatingSystem.IsMacOS() ? "bundleEntry"
            : "ModuleEntry";

        if (NativeLibrary.TryGetExport(_handle, entry, out var fn))
        {
            var init = Marshal.GetDelegateForFunctionPointer<EntryDelegate>(fn);
            // On Linux ModuleEntry expects the bundle handle; passing the
            // module handle is what the SDK reference host does too.
            if (!init(_handle))
                throw new InvalidOperationException($"VST3 entry point '{entry}' returned false: {Path}");
            _entered = true;
        }
        else
        {
            // Some older modules have no explicit entry point.
            _entered = true;
        }

        // Store the exit delegate for guaranteed cleanup
        StoreExitDelegate();
    }

    private void StoreExitDelegate()
    {
        var exit = OperatingSystem.IsWindows() ? "ExitDll"
            : OperatingSystem.IsMacOS() ? "bundleExit"
            : "ModuleExit";

        if (NativeLibrary.TryGetExport(_handle, exit, out var fn))
        {
            _exitDelegate = Marshal.GetDelegateForFunctionPointer<ExitDelegate>(fn);
        }
    }

    /// <summary>
    /// Gets the VST3 plugin factory interface.
    /// </summary>
    /// <returns>A pointer to the plugin factory.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the module has been disposed.</exception>
    public nint GetFactory()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!NativeLibrary.TryGetExport(_handle, "GetPluginFactory", out var fn))
            throw new EntryPointNotFoundException("GetPluginFactory missing - not a valid VST3 module");

        var getFactory = Marshal.GetDelegateForFunctionPointer<GetFactoryDelegate>(fn);
        return getFactory();
    }

    /// <summary>
    /// Finalizer to ensure the native module is properly disposed if the object is not explicitly disposed.
    /// </summary>
    ~NativeModule()
    {
        Dispose(false);
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown if called after the module has been disposed.</exception>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        _disposed = true;

        if (disposing)
        {
            // Dispose managed state (managed objects referenced from fields)
        }

        // Nothing to release if Load failed before a handle was obtained.
        if (_handle == 0)
            return;

        // Take the exit delegate out of the field so it runs at most once, and only while
        // the handle is still valid: it runs before NativeLibrary.Free, never after.
        var exit = _exitDelegate;
        _exitDelegate = null;
        try
        {
            if (_entered && exit != null)
                exit();
        }
        finally
        {
            NativeLibrary.Free(_handle);
            _handle = 0;
        }
    }

    public bool Equals(NativeModule? other)
    {
        if (other is null)
            return false;

        return Path == other.Path;
    }

    public override bool Equals(object? obj) => Equals(obj as NativeModule);

    public override int GetHashCode() => HashCode.Combine(Path);

    public static bool operator ==(NativeModule? left, NativeModule? right) => left?.Equals(right) ?? false;
    public static bool operator !=(NativeModule? left, NativeModule? right) => !(left == right);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate bool EntryDelegate(nint handle);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ExitDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint GetFactoryDelegate();
}