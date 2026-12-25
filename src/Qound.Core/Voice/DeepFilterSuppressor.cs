using System.Runtime.InteropServices;
using System.Text;
using Qound.Core.Audio;

namespace Qound.Core.Voice;

/// <summary>
/// High quality noise cancellation powered by DeepFilterNet libDF C API (<c>df.dll</c> +
/// <c>DeepFilterNet3_onnx.tar.gz</c>, 480-sample / 10 ms frames at 48 kHz, ~40 ms algorithmic latency).
/// Zero per-frame heap allocations in <see cref="Process"/>.
/// </summary>
public sealed unsafe class DeepFilterSuppressor : INoiseSuppressor
{
    public const string DllName = "df.dll";
    public const string ModelFileName = "DeepFilterNet3_onnx.tar.gz";
    public const int ExpectedFrameSize = 480;
    public const int DefaultLatencySamples = AudioFormat.EngineRate * 40 / 1000; // 1920 samples = 40 ms

    private readonly IntPtr libraryHandle;
    private readonly delegate* unmanaged[Cdecl]<byte*, float, byte*, IntPtr> createFn;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, nuint> getFrameLengthFn;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float> processFn;
    private readonly delegate* unmanaged[Cdecl]<IntPtr, void> freeFn;
    private readonly float[] scratchIn = new float[ExpectedFrameSize];
    private readonly float[] scratchOut = new float[ExpectedFrameSize];
    private IntPtr state;
    private bool disposed;

    private DeepFilterSuppressor(
        IntPtr libraryHandle,
        string modelPath,
        delegate* unmanaged[Cdecl]<byte*, float, byte*, IntPtr> createFn,
        delegate* unmanaged[Cdecl]<IntPtr, nuint> getFrameLengthFn,
        delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float> processFn,
        delegate* unmanaged[Cdecl]<IntPtr, void> freeFn)
    {
        this.libraryHandle = libraryHandle;
        this.createFn = createFn;
        this.getFrameLengthFn = getFrameLengthFn;
        this.processFn = processFn;
        this.freeFn = freeFn;

        var pathBytes = Encoding.UTF8.GetBytes(modelPath + '\0');
        fixed (byte* pPath = pathBytes)
        {
            state = this.createFn(pPath, 100f, null);
        }

        if (state == IntPtr.Zero)
        {
            throw new InvalidOperationException("df_create returned null.");
        }

        var len = (int)this.getFrameLengthFn(state);
        FrameSize = len > 0 ? len : ExpectedFrameSize;
    }

    public int FrameSize { get; }

    public int LatencySamples => DefaultLatencySamples;

    public TimeSpan Latency => TimeSpan.FromSeconds((double)LatencySamples / AudioFormat.EngineRate);

    /// <summary>Attempts to load <c>df.dll</c> and its ONNX model from the app's native folder.</summary>
    public static (DeepFilterSuppressor? Suppressor, NativeLoadResult LoadResult) TryCreate(string appBaseDirectory)
    {
        var modelPath = NativeLibraryLoader.NativePath(appBaseDirectory, ModelFileName);
        if (!File.Exists(modelPath))
        {
            return (null, new NativeLoadResult(NativeLoadStatus.Missing, IntPtr.Zero, modelPath, "Model file not found."));
        }

        var loaded = NativeLibraryLoader.TryLoad(appBaseDirectory, DllName);
        if (loaded.Status != NativeLoadStatus.Available)
        {
            return (null, loaded);
        }

        try
        {
            var createPtr = NativeLibrary.GetExport(loaded.Handle, "df_create");
            var frameLenPtr = NativeLibrary.GetExport(loaded.Handle, "df_get_frame_length");
            var processPtr = NativeLibrary.GetExport(loaded.Handle, "df_process_frame");
            var freePtr = NativeLibrary.GetExport(loaded.Handle, "df_free");

            var instance = new DeepFilterSuppressor(
                loaded.Handle,
                modelPath,
                (delegate* unmanaged[Cdecl]<byte*, float, byte*, IntPtr>)createPtr,
                (delegate* unmanaged[Cdecl]<IntPtr, nuint>)frameLenPtr,
                (delegate* unmanaged[Cdecl]<IntPtr, float*, float*, float>)processPtr,
                (delegate* unmanaged[Cdecl]<IntPtr, void>)freePtr);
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
        if (disposed || state == IntPtr.Zero || input.Length != FrameSize || output.Length < FrameSize)
        {
            input.CopyTo(output);
            return;
        }

        input.CopyTo(scratchIn);
        fixed (float* pIn = scratchIn)
        fixed (float* pOut = scratchOut)
        {
            processFn(state, pIn, pOut);
        }

        scratchOut.AsSpan(0, FrameSize).CopyTo(output);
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
            freeFn(state);
            state = IntPtr.Zero;
        }

        if (libraryHandle != IntPtr.Zero)
        {
            NativeLibrary.Free(libraryHandle);
        }
    }
}
