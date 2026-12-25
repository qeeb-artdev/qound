using System.Runtime.InteropServices;

namespace Qound.Core.Voice;

public enum NativeLoadStatus
{
    Available,
    Missing,
    Failed,
}

public sealed record NativeLoadResult(NativeLoadStatus Status, IntPtr Handle, string FullPath, string? Error);

/// <summary>
/// Loads native noise-cancellation DLLs exclusively from the application's <c>runtimes/win-x64/native</c> folder by
/// full path (never searching PATH, preventing DLL planting). Never throws.
/// </summary>
public static class NativeLibraryLoader
{
    public static string NativePath(string appBaseDirectory, string fileName) =>
        Path.Combine(appBaseDirectory, "runtimes", "win-x64", "native", fileName);

    public static NativeLoadResult TryLoad(string appBaseDirectory, string fileName)
    {
        var fullPath = NativePath(appBaseDirectory, fileName);
        if (!File.Exists(fullPath))
        {
            return new NativeLoadResult(NativeLoadStatus.Missing, IntPtr.Zero, fullPath, "File not found.");
        }

        try
        {
            if (NativeLibrary.TryLoad(fullPath, out var handle))
            {
                return new NativeLoadResult(NativeLoadStatus.Available, handle, fullPath, null);
            }

            return new NativeLoadResult(NativeLoadStatus.Failed, IntPtr.Zero, fullPath, "NativeLibrary.TryLoad returned false.");
        }
        catch (Exception ex)
        {
            return new NativeLoadResult(NativeLoadStatus.Failed, IntPtr.Zero, fullPath, ex.Message);
        }
    }
}
