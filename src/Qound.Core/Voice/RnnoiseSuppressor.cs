using System.Runtime.InteropServices;
using Qound.Core.Audio;

namespace Qound.Core.Voice;

/// <summary>
/// Standard noise cancellation powered by xiph RNNoise (<c>rnnoise.dll</c>, 480-sample / 10 ms frames at 48 kHz).
/// Scales float samples into RNNoise's 16-bit range (x 32768) and back, with zero per-frame allocations.
/// </summary>
public sealed unsafe class RnnoiseSuppressor : INoiseSuppressor
{
    public const string DllName = "rnnoise.dll";
    public const int ExpectedFrameSize = 480;
    private const float ToInt16Scale = 32768f;
    private const float FromInt16Scale = 1f / 32768f;

    private readonly IntPtr libraryHandle;
    private readonly bool ownsLibraryHandle;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr> createFn;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float> processFn;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, void> destroyFn;
    private readonly float[] scaledIn = new float[ExpectedFrameSize];
    private readonly float[] scaledOut = new float[ExpectedFrameSize];
    private IntPtr state;
    private bool disposed;

    private RnnoiseSuppressor(
        IntPtr libraryHandle,
        bool ownsLibraryHandle,
        delegate* unmanaged[Cdecl]<IntPtr, IntPtr> createFn,
        delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float> processFn,
        delegate* unmanaged[Cdecl]<IntPtr, void> destroyFn)
    {
        this.libraryHandle = libraryHandle;
        this.ownsLibraryHandle = ownsLibraryHandle;
        this.createFn = createFn;
        this.processFn = processFn;
        this.destroyFn = destroyFn;
        state = this.createFn(IntPtr.Zero);
        if (state == IntPtr.Zero)
        {
            throw new InvalidOperationException("rnnoise_create returned null.");
        }
    }

    public int FrameSize => ExpectedFrameSize;

    public int LatencySamples => ExpectedFrameSize;

    public TimeSpan Latency => TimeSpan.FromSeconds((double)LatencySamples / AudioFormat.EngineRate);

    /// <summary>Attempts to load <c>rnnoise.dll</c> from the app folder and create a suppressor instance.</summary>
    public static (RnnoiseSuppressor? Suppressor, NativeLoadResult LoadResult) TryCreate(string appBaseDirectory)
    {
        var loaded = NativeLibraryLoader.TryLoad(appBaseDirectory, DllName);
        if (loaded.Status != NativeLoadStatus.Available)
        {
            return (null, loaded);
        }

        try
        {
            var createPtr = NativeLibrary.GetExport(loaded.Handle, "rnnoise_create");
            var processPtr = NativeLibrary.GetExport(loaded.Handle, "rnnoise_process_frame");
            var destroyPtr = NativeLibrary.GetExport(loaded.Handle, "rnnoise_destroy");
            var instance = new RnnoiseSuppressor(
                loaded.Handle,
                ownsLibraryHandle: true,
                (delegate* unmanaged[Cdecl]<IntPtr, IntPtr>)createPtr,
                (delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float>)processPtr,
                (delegate* unmanaged[Cdecl]<IntPtr, void>)destroyPtr);
            return (instance, loaded);
        }
        catch (Exception ex)
        {
            NativeLibrary.Free(loaded.Handle);
            return (null, new NativeLoadResult(NativeLoadStatus.Failed, IntPtr.Zero, loaded.FullPath, ex.Message));
        }
    }

    public void Process(ReadOnlySpan<float> input, Span<float> output)
    {
        if (disposed || state == IntPtr.Zero || input.Length != ExpectedFrameSize || output.Length < ExpectedFrameSize)
        {
            input.CopyTo(output);
            return;
        }

        for (var i = 0; i < ExpectedFrameSize; i++)
        {
            scaledIn[i] = input[i] * ToInt16Scale;
        }

        fixed (float* pIn = scaledIn)
        fixed (float* pOut = scaledOut)
        {
            processFn(state, pOut, pIn);
        }

        for (var i = 0; i < ExpectedFrameSize; i++)
        {
            output[i] = scaledOut[i] * FromInt16Scale;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (state != IntPtr.Zero)
        {
            destroyFn(state);
            state = IntPtr.Zero;
        }

        if (ownsLibraryHandle && libraryHandle != IntPtr.Zero)
        {
            NativeLibrary.Free(libraryHandle);
        }
    }
}
