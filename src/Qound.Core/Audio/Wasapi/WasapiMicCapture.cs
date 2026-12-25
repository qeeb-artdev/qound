using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Qound.Core.Devices;
using Qound.Core.Voice;

namespace Qound.Core.Audio.Wasapi;

/// <summary>
/// WASAPI shared, event-driven microphone capture (10 ms period). Converts incoming IEEE float, 16-bit PCM, or 24-bit
/// PCM packets into a reusable float scratch buffer with zero per-packet allocations. Never writes mic audio to disk.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiMicCapture : IAudioCapture
{
    private readonly MMDevice device;
    private readonly WasapiRecorder capture;
    private float[] scratch = new float[4096];
    private AudioCaptureHandler? handler;
    private volatile bool stopping;
    private volatile bool disposed;

    public WasapiMicCapture(MMDevice device)
    {
        this.device = device;
        capture = new WasapiRecorderBuilder()
            .WithDevice(device)
            .WithSharedMode()
            .WithEventSync()
            .WithBufferLength(10)
            .WithMmcssThreadPriority("Pro Audio")
            .Build();
        SampleRate = capture.WaveFormat.SampleRate;
        Channels = capture.WaveFormat.Channels;
        capture.DataAvailable += OnDataAvailable;
        capture.RecordingStopped += OnRecordingStopped;
    }

    public event EventHandler? Invalidated;

    public int SampleRate { get; }

    public int Channels { get; }

    public void Start(AudioCaptureHandler onSamples)
    {
        handler = onSamples;
        stopping = false;
        capture.StartRecording();
    }

    public void Stop()
    {
        stopping = true;
        try
        {
            capture.StopRecording();
        }
        catch
        {
            // Ignore teardown race.
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        stopping = true;
        capture.DataAvailable -= OnDataAvailable;
        capture.RecordingStopped -= OnRecordingStopped;
        try
        {
            capture.StopRecording();
        }
        catch
        {
            // Ignore teardown race.
        }

        capture.Dispose();
        device.Dispose();
    }

    private void OnDataAvailable(ReadOnlySpan<byte> bytes, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        var callback = handler;
        if (stopping || disposed || callback is null || bytes.IsEmpty)
        {
            return;
        }

        var qpc = qpcPosition > 0 ? qpcPosition : Stopwatch.GetTimestamp();
        var fmt = capture.WaveFormat;
        var silent = flags.HasFlag(AudioClientBufferFlags.Silent);

        if (fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32))
        {
            var count = bytes.Length / 4;
            if (silent)
            {
                EnsureScratch(count);
                scratch.AsSpan(0, count).Clear();
                callback(scratch.AsSpan(0, count), qpc);
            }
            else
            {
                callback(MemoryMarshal.Cast<byte, float>(bytes), qpc);
            }

            return;
        }

        if (fmt.BitsPerSample == 16)
        {
            var count = bytes.Length / 2;
            EnsureScratch(count);
            if (silent)
            {
                scratch.AsSpan(0, count).Clear();
            }
            else
            {
                var ints = MemoryMarshal.Cast<byte, short>(bytes);
                for (var i = 0; i < count; i++)
                {
                    scratch[i] = ints[i] / 32768f;
                }
            }

            callback(scratch.AsSpan(0, count), qpc);
            return;
        }

        if (fmt.BitsPerSample == 24)
        {
            var count = bytes.Length / 3;
            EnsureScratch(count);
            if (silent)
            {
                scratch.AsSpan(0, count).Clear();
            }
            else
            {
                for (var i = 0; i < count; i++)
                {
                    var o = i * 3;
                    var val = (bytes[o] << 8) | (bytes[o + 1] << 16) | (bytes[o + 2] << 24);
                    scratch[i] = val / 2147483648f;
                }
            }

            callback(scratch.AsSpan(0, count), qpc);
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (!stopping && !disposed)
        {
            Invalidated?.Invoke(this, EventArgs.Empty);
        }
    }

    private void EnsureScratch(int count)
    {
        if (scratch.Length < count)
        {
            scratch = new float[count];
        }
    }
}

/// <summary>Opens a <see cref="WasapiMicCapture"/> for a specific Windows recording device id.</summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiCaptureFactory : ICaptureFactory
{
    public IAudioCapture Open(AudioDevice device)
    {
        using var enumerator = new MMDeviceEnumerator();
        return new WasapiMicCapture(enumerator.GetDevice(device.Id));
    }
}
